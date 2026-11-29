using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>
/// Real repositories and <see cref="ThreatAssessmentService"/> on a test database; only
/// SignalR, the AI classifier, the queue and the report service are substitutes.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class ClassificationServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly IHubContext<ReportsHub, IReportsHubClient> hub = Substitute.For<
        IHubContext<ReportsHub, IReportsHubClient>
    >();

    private TestDatabase database = null!;
    private AppDbContext db = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
    }

    public async Task DisposeAsync() => await db.DisposeAsync();

    private ClassificationService Service(AppDbContext context)
    {
        var reportService = Substitute.For<IReportService>();
        reportService.GetPanelReport(default, default).ReturnsForAnyArgs([]);

        var threats = new ThreatAssessmentService(
            context,
            Substitute.For<IThreatClassifier>(),
            hub,
            NullLogger<ThreatAssessmentService>.Instance,
            reportService,
            new TrackingService(
                context,
                Substitute.For<IClassificationQueue>(),
                hub,
                NullLogger<TrackingService>.Instance
            )
        );

        return new ClassificationService(
            new ClassificationRepository(context),
            new AuditLogRepository(context),
            threats,
            hub
        );
    }

    private static OfficerReviewRequest Keep(int level)
    {
        return new(level, null);
    }

    private static OfficerReviewRequest Change(int level)
    {
        return new(level, "Na nagraniu widać ptaka, nie drona.");
    }

    [Fact]
    public async Task GetQueue_MapsSourceReasonsAndOfficerDecision()
    {
        var officer = await db.UserAsync(displayName: "Piotr Oficer", role: UserRole.Officer);
        var fromReport = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 3
        );
        var fromTrack = await db.AiClassificationAsync(track: await db.TrackAsync(), level: 4);
        await db.OfficerReviewAsync(fromReport, officer, level: 2);

        var service = Service(db);
        var pending = Assert.Single(await service.GetQueue("pending", null, default));
        var reviewed = Assert.Single(await service.GetQueue("reviewed", null, default));

        Assert.Equal(fromTrack.Id, pending.Id);
        Assert.Equal("track", pending.Source);
        Assert.Equal(["Powód testowy."], pending.AiReasons);
        Assert.Null(pending.OfficerLevel);

        Assert.Equal(fromReport.Id, reviewed.Id);
        Assert.Equal("report", reviewed.Source);
        Assert.Equal(3, reviewed.AiLevel);
        Assert.Equal(2, reviewed.OfficerLevel);
        Assert.Equal("Piotr Oficer", reviewed.OfficerName);
    }

    [Fact]
    public async Task Review_UnknownId_ReturnsNotFound()
    {
        var (outcome, _) = await Service(db)
            .Review(12345, Keep(2), TestCurrentUser.Create(db, roles: "officer"), default);

        Assert.Equal(ReviewOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task Review_OfOfficerClassification_ReturnsNotFound()
    {
        var ai = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));
        var review = await db.OfficerReviewAsync(ai, await db.UserAsync(), level: 2);

        var (outcome, _) = await Service(db)
            .Review(review.Id, Keep(2), TestCurrentUser.Create(db, roles: "officer"), default);

        Assert.Equal(ReviewOutcome.NotFound, outcome);
    }

    [Theory]
    [InlineData(1, null)] // different level than AI, no justification
    [InlineData(1, "krótko")] // justification too short
    [InlineData(7, "Uzasadnienie wystarczająco długie")] // outside the 0–4 scale
    public async Task Review_InvalidRequest_ReturnsInvalidAndSavesNothing(
        int level,
        string? justification
    )
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 3
        );

        var (outcome, error) = await Service(db)
            .Review(
                ai.Id,
                new OfficerReviewRequest(level, justification),
                TestCurrentUser.Create(db, roles: "officer"),
                default
            );

        Assert.Equal(ReviewOutcome.Invalid, outcome);
        Assert.NotNull(error);
        await using var check = database.NewContext();
        Assert.False(
            await check.Classifications.AnyAsync(c => c.Source == ClassificationSource.Officer)
        );
    }

    [Fact]
    public async Task Review_ConfirmingAiLevel_SavesOfficerClassificationAuditAndNotifies()
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 2
        );
        var currentUser = TestCurrentUser.Create(db, name: "Piotr Oficer", roles: "officer");

        var (outcome, _) = await Service(db).Review(ai.Id, Keep(2), currentUser, default);

        Assert.Equal(ReviewOutcome.Reviewed, outcome);
        var me = await currentUser.GetOrCreateAsync();

        await using var check = database.NewContext();
        var review = await check.Classifications.SingleAsync(c => c.BasedOnAiId == ai.Id);
        Assert.Equal(ClassificationSource.Officer, review.Source);
        Assert.Equal((short)2, review.ThreatLevel);
        Assert.Equal(me.Id, review.OfficerId);
        Assert.Equal(ai.ReportId, review.ReportId);
        Assert.Null(review.Justification);

        var audit = await check.AuditLog.SingleAsync();
        Assert.Equal("classification.reviewed", audit.Action);
        Assert.Equal(ai.Id.ToString(), audit.EntityId);

        await hub.Clients.All.Received(1).ClassificationReviewed(ai.Id);
    }

    [Fact]
    public async Task Review_SecondReviewOfSameItem_ReturnsAlreadyReviewed()
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 2
        );
        await Service(db)
            .Review(ai.Id, Keep(2), TestCurrentUser.Create(db, roles: "officer"), default);

        await using var otherOfficerContext = database.NewContext();
        var (outcome, error) = await Service(otherOfficerContext)
            .Review(
                ai.Id,
                Change(0),
                TestCurrentUser.Create(otherOfficerContext, roles: "officer"),
                default
            );

        Assert.Equal(ReviewOutcome.AlreadyReviewed, outcome);
        Assert.Contains("innego oficera", error);
        await using var check = database.NewContext();
        Assert.Equal(1, await check.Classifications.CountAsync(c => c.BasedOnAiId == ai.Id));
    }

    [Fact]
    public async Task Review_RaisingToAlertLevel_CreatesAlert()
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 1
        );

        await Service(db)
            .Review(ai.Id, Change(4), TestCurrentUser.Create(db, roles: "officer"), default);

        await using var check = database.NewContext();
        var alert = await check.Alerts.Include(a => a.Classification).SingleAsync();
        Assert.Equal(AlertStatus.New, alert.Status);
        Assert.Equal((short)4, alert.ThreatLevel);
        Assert.Equal(ClassificationSource.Officer, alert.Classification.Source);
        await hub.Clients.All.ReceivedWithAnyArgs(1).AlertRaised(default!);
    }

    [Fact]
    public async Task Review_LoweringToZero_ClosesOpenAlertAsFalseAlarm()
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 4
        );
        await db.AlertAsync(ai);

        await Service(db)
            .Review(ai.Id, Change(0), TestCurrentUser.Create(db, roles: "officer"), default);

        await using var check = database.NewContext();
        var alert = await check.Alerts.SingleAsync();
        Assert.Equal(AlertStatus.FalseAlarm, alert.Status);
        Assert.NotNull(alert.ResolvedAt);
    }

    [Fact]
    public async Task Review_OfTrack_UpdatesTrackThreatLevel()
    {
        var track = await db.TrackAsync();
        var ai = await db.AiClassificationAsync(track: track, level: 2);

        await Service(db)
            .Review(ai.Id, Change(0), TestCurrentUser.Create(db, roles: "officer"), default);

        await using var check = database.NewContext();
        Assert.Equal((short)0, (await check.TrackedObjects.SingleAsync()).CurrentThreatLevel);
    }
}
