using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>
/// Real repositories and tracking on a test database; only SignalR, the AI classifier
/// and the classification queue are substitutes.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class ThreatServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly IHubContext<ReportsHub, IReportsHubClient> hub = Substitute.For<
        IHubContext<ReportsHub, IReportsHubClient>
    >();

    private readonly IThreatClassifier classifier = Substitute.For<IThreatClassifier>();

    private TestDatabase database = null!;
    private AppDbContext db = null!;

    public async Task InitializeAsync()
    {
        database = await postgres.CreateDatabaseAsync();
        db = database.NewContext();
    }

    public async Task DisposeAsync() => await db.DisposeAsync();

    private ThreatService Service(CurrentUserService? currentUser = null)
    {
        return new ThreatService(
            db,
            new ClassificationRepository(db),
            currentUser ?? TestCurrentUser.Create(db, name: "Piotr Oficer", roles: "officer"),
            new AuditLogRepository(db),
            new AlertRepository(db),
            new ReportRepository(db),
            new TrackedObjectRepository(db),
            classifier,
            new TrackingService(
                Substitute.For<IClassificationQueue>(),
                hub,
                new TrackedObjectRepository(db),
                new TrackPointRepository(db),
                NullLogger<TrackingService>.Instance
            ),
            hub,
            NullLogger<ThreatService>.Instance
        );
    }

    private static ThreatSuggestion Suggestion(int level, string objectType = "drone") =>
        new(level, 0.9, objectType, ["Powód A.", "Powód B."], "heuristic", "2");

    private static ClassifyReportRequest Classify(
        int level,
        string justification = "Widoczny dron nad osiedlem.",
        long? basedOnAiId = null
    ) => new(level, "drone", justification, basedOnAiId);

    // ---------- Alerts: acknowledge / resolve ----------

    [Fact]
    public async Task AcknowledgeAlert_UnknownId_ReturnsNotFound()
    {
        var (outcome, _) = await Service().AcknowledgeAlert(12345, default);

        Assert.Equal(ThreatOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task AcknowledgeAlert_New_SetsAcknowledgedByMe_AuditsAndNotifies()
    {
        var alert = await db.AlertAsync(
            await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 3)
        );
        var currentUser = TestCurrentUser.Create(db, name: "Piotr Oficer", roles: "officer");

        var (outcome, error) = await Service(currentUser).AcknowledgeAlert(alert.Id, default);

        Assert.Equal(ThreatOutcome.Ok, outcome);
        Assert.Null(error);
        var me = await currentUser.GetOrCreateAsync();

        await using var check = database.NewContext();
        var saved = await check.Alerts.SingleAsync();
        Assert.Equal(AlertStatus.Acknowledged, saved.Status);
        Assert.Equal(me.Id, saved.AcknowledgedById);
        Assert.NotNull(saved.AcknowledgedAt);

        var audit = await check.AuditLog.SingleAsync();
        Assert.Equal("acknowledge_alert", audit.Action);
        Assert.Equal(alert.Id.ToString(), audit.EntityId);

        await hub
            .Clients.All.Received(1)
            .AlertUpdated(
                Arg.Is<AlertDto>(a =>
                    a.Id == alert.Id
                    && a.Status == "Acknowledged"
                    && a.AcknowledgedBy == "Piotr Oficer"
                )
            );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AcknowledgeAlert_NotNew_ReturnsConflict(bool acknowledged, bool resolved)
    {
        var alert = await db.AlertAsync(
            await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 3),
            acknowledged,
            resolved
        );

        var (outcome, error) = await Service().AcknowledgeAlert(alert.Id, default);

        Assert.Equal(ThreatOutcome.Conflict, outcome);
        Assert.NotNull(error);
        Assert.False(await db.AuditLog.AnyAsync());
    }

    [Fact]
    public async Task Resolve_UnknownId_ReturnsNotFound()
    {
        var (outcome, _) = await Service().Resolve(12345, new ResolveAlertRequest(false), default);

        Assert.Equal(ThreatOutcome.NotFound, outcome);
    }

    [Theory]
    [InlineData(false, AlertStatus.Resolved)]
    [InlineData(true, AlertStatus.FalseAlarm)]
    public async Task Resolve_Open_ClosesWithStatus_FillsAcknowledgedAndAudits(
        bool falseAlarm,
        AlertStatus expected
    )
    {
        var alert = await db.AlertAsync(
            await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 3)
        );

        var (outcome, _) = await Service()
            .Resolve(alert.Id, new ResolveAlertRequest(falseAlarm), default);

        Assert.Equal(ThreatOutcome.Ok, outcome);
        await using var check = database.NewContext();
        var saved = await check.Alerts.SingleAsync();
        Assert.Equal(expected, saved.Status);
        Assert.NotNull(saved.ResolvedAt);
        Assert.NotNull(saved.AcknowledgedById);
        Assert.NotNull(saved.AcknowledgedAt);
        Assert.Contains(
            falseAlarm ? "true" : "false",
            (await check.AuditLog.SingleAsync(a => a.Action == "resolve_alert")).Details
        );
        await hub.Clients.All.ReceivedWithAnyArgs(1).AlertUpdated(default!);
    }

    [Fact]
    public async Task Resolve_AlreadyClosed_ReturnsConflict()
    {
        var alert = await db.AlertAsync(
            await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 3),
            resolved: true
        );

        var (outcome, _) = await Service()
            .Resolve(alert.Id, new ResolveAlertRequest(false), default);

        Assert.Equal(ThreatOutcome.Conflict, outcome);
    }

    // ---------- Reading ----------

    [Fact]
    public async Task GetAlerts_DefaultsToOpenOnly()
    {
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 3
        );
        var open = await db.AlertAsync(ai);
        await db.AlertAsync(ai, resolved: true);

        var defaults = await Service().GetAlerts(null, default);
        var all = await Service().GetAlerts(false, default);

        Assert.Equal([open.Id], defaults.Select(a => a.Id));
        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task GetClassifications_ReturnsClassificationsOfThatReport()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        var ai = await db.AiClassificationAsync(report);
        await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));

        var list = await Service().GetClassifications(report.Id, default);

        Assert.Equal([ai.Id], list.Select(c => c.Id));
    }

    // ---------- Officer classification of a report ----------

    [Theory]
    [InlineData(-1, "Uzasadnienie")]
    [InlineData(5, "Uzasadnienie")]
    [InlineData(2, "   ")]
    public async Task SetClassification_InvalidRequest_ReturnsInvalidAndSavesNothing(
        int level,
        string justification
    )
    {
        var report = await db.ReportAsync(await db.UserAsync());

        var (outcome, result, error) = await Service()
            .SetClassification(report.Id, Classify(level, justification), default);

        Assert.Equal(ThreatOutcome.Invalid, outcome);
        Assert.Null(result);
        Assert.NotNull(error);
        Assert.False(await db.Classifications.AnyAsync());
    }

    [Fact]
    public async Task SetClassification_UnknownReport_ReturnsNotFound()
    {
        var (outcome, result, _) = await Service().SetClassification(12345, Classify(2), default);

        Assert.Equal(ThreatOutcome.NotFound, outcome);
        Assert.Null(result);
    }

    [Fact]
    public async Task SetClassification_BasedOnAiOfAnotherReport_ReturnsInvalid()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        var foreignAi = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));

        var (outcome, _, error) = await Service()
            .SetClassification(report.Id, Classify(2, basedOnAiId: foreignAi.Id), default);

        Assert.Equal(ThreatOutcome.Invalid, outcome);
        Assert.Contains("nie dotyczy", error);
    }

    [Fact]
    public async Task SetClassification_Valid_SavesOnceAuditsAndReturnsDto()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        var ai = await db.AiClassificationAsync(report, level: 2);

        var (outcome, result, _) = await Service()
            .SetClassification(
                report.Id,
                Classify(1, "  Ptak, nie dron.  ", basedOnAiId: ai.Id),
                default
            );

        Assert.Equal(ThreatOutcome.Ok, outcome);
        Assert.NotNull(result);
        Assert.Equal("Officer", result.Source);
        Assert.Equal("Piotr Oficer", result.OfficerName);
        Assert.Equal(ai.Id, result.BasedOnAiId);
        Assert.Equal("Ptak, nie dron.", result.Justification);

        await using var check = database.NewContext();
        var officerClassification = await check.Classifications.SingleAsync(c =>
            c.Source == ClassificationSource.Officer
        );
        Assert.Equal(result.Id, officerClassification.Id);
        Assert.Equal(1, await check.AuditLog.CountAsync(a => a.Action == "classify_report"));
        Assert.False(await check.Alerts.AnyAsync());
    }

    [Fact]
    public async Task SetClassification_AlertLevel_CreatesAlertAndNotifies()
    {
        var report = await db.ReportAsync(await db.UserAsync());

        await Service().SetClassification(report.Id, Classify(4), default);

        await using var check = database.NewContext();
        var alert = await check.Alerts.Include(a => a.Classification).SingleAsync();
        Assert.Equal(AlertStatus.New, alert.Status);
        Assert.Equal((short)4, alert.ThreatLevel);
        Assert.Equal(report.Id, alert.Classification.ReportId);
        await hub
            .Clients.All.Received(1)
            .AlertRaised(Arg.Is<AlertDto>(a => a.Id == alert.Id && a.ReportId == report.Id));
    }

    [Fact]
    public async Task SetClassification_HigherLevel_RaisesExistingOpenAlert()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        var ai = await db.AiClassificationAsync(report, level: 3);
        var alert = await db.AlertAsync(ai);

        var (_, result, _) = await Service().SetClassification(report.Id, Classify(4), default);

        await using var check = database.NewContext();
        var saved = await check.Alerts.SingleAsync();
        Assert.Equal(alert.Id, saved.Id);
        Assert.Equal((short)4, saved.ThreatLevel);
        Assert.Equal(result!.Id, saved.ClassificationId);
        Assert.NotEqual(ai.Id, saved.ClassificationId);
    }

    [Fact]
    public async Task SetClassification_LowLevel_ResolvesOpenAlert_ZeroAsFalseAlarm()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        await db.AlertAsync(await db.AiClassificationAsync(report, level: 3));

        await Service().SetClassification(report.Id, Classify(0), default);

        await using var check = database.NewContext();
        var saved = await check.Alerts.SingleAsync();
        Assert.Equal(AlertStatus.FalseAlarm, saved.Status);
        Assert.NotNull(saved.ResolvedAt);
        Assert.NotNull(saved.AcknowledgedById);
    }

    // ---------- AI assessment of a report ----------

    [Fact]
    public async Task RunAiAssessment_SavesAiClassificationFromClassifier()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        classifier.ClassifyAsync(default!, default).ReturnsForAnyArgs(Suggestion(2));

        await Service().RunAiAssessmentAsync(report.Id, default);

        await using var check = database.NewContext();
        var ai = await check.Classifications.SingleAsync();
        Assert.Equal(ClassificationSource.Ai, ai.Source);
        Assert.Equal(report.Id, ai.ReportId);
        Assert.Equal((short)2, ai.ThreatLevel);
        Assert.Equal("heuristic", ai.AiModelName);
        Assert.Equal("2", ai.AiModelVersion);
        Assert.Equal("Powód A. Powód B.", ai.Justification);
        Assert.False(await check.Alerts.AnyAsync());
    }

    [Fact]
    public async Task RunAiAssessment_PassesWitnessesVideoAndMockFlagToClassifier()
    {
        var reporter = await db.UserAsync();
        var report = await db.ReportAsync(reporter, description: "Dron nad szkołą");
        report.DeviceInfo = """{"LocationFromMockProvider":true}""";
        await db.SaveChangesAsync();
        await db.MediaAsync(report, MediaKind.Video);
        // A witness: another user, same place and time. The reporter's own reports don't count.
        await db.ReportAsync(await db.UserAsync(), reportedAt: report.ReportedAt.AddMinutes(10));
        await db.ReportAsync(reporter, reportedAt: report.ReportedAt.AddMinutes(5));
        classifier.ClassifyAsync(default!, default).ReturnsForAnyArgs(Suggestion(1));

        await Service().RunAiAssessmentAsync(report.Id, default);

        await classifier
            .Received(1)
            .ClassifyAsync(
                Arg.Is<ThreatInput>(i =>
                    i.Description == "Dron nad szkołą"
                    && i.HasVideo
                    && i.LocationFromMockProvider
                    && i.IndependentWitnessesNearby == 1
                    && !i.ConfirmedBySensors
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RunAiAssessment_AlreadyAssessed_DoesNothing()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        await db.AiClassificationAsync(report);

        await Service().RunAiAssessmentAsync(report.Id, default);

        await classifier.DidNotReceiveWithAnyArgs().ClassifyAsync(default!, default);
        Assert.Equal(1, await db.Classifications.CountAsync());
    }

    [Fact]
    public async Task RunAiAssessment_UnknownReport_DoesNothing()
    {
        await Service().RunAiAssessmentAsync(12345, default);

        await classifier.DidNotReceiveWithAnyArgs().ClassifyAsync(default!, default);
    }

    [Fact]
    public async Task RunAiAssessment_AlertLevel_CreatesAlert()
    {
        var report = await db.ReportAsync(await db.UserAsync());
        classifier.ClassifyAsync(default!, default).ReturnsForAnyArgs(Suggestion(3));

        await Service().RunAiAssessmentAsync(report.Id, default);

        await using var check = database.NewContext();
        Assert.Equal((short)3, (await check.Alerts.SingleAsync()).ThreatLevel);
        await hub.Clients.All.ReceivedWithAnyArgs(1).AlertRaised(default!);
    }

    [Fact]
    public async Task RunAiAssessment_LowLevel_DoesNotCloseOpenAlert()
    {
        // Only an officer may close an alert; a lower AI suggestion leaves it open.
        // The report has an officer classification with an open alert, but no AI one yet.
        var report = await db.ReportAsync(await db.UserAsync());
        var officerClassification = new Data.Entities.Classification
        {
            ReportId = report.Id,
            ThreatLevel = 3,
            Source = ClassificationSource.Officer,
            OfficerId = (await db.UserAsync(role: UserRole.Officer)).Id,
            Justification = "Ocena oficera.",
        };
        db.Classifications.Add(officerClassification);
        await db.SaveChangesAsync();
        await db.AlertAsync(officerClassification);
        classifier.ClassifyAsync(default!, default).ReturnsForAnyArgs(Suggestion(0));

        await Service().RunAiAssessmentAsync(report.Id, default);

        await using var check = database.NewContext();
        Assert.Equal(AlertStatus.New, (await check.Alerts.SingleAsync()).Status);
        Assert.Equal(2, await check.Classifications.CountAsync());
    }

    // ---------- AI assessment of a track ----------

    [Fact]
    public async Task RunTrackAssessment_FewerThanThreeSensorPoints_DoesNothing()
    {
        var station = await db.StationWithDevicesAsync(DeviceStatus.Online);
        var radar = station.Devices[0];
        var track = await db.TrackAsync();
        var now = DateTime.UtcNow;
        await db.TrackPointAsync(track, now.AddSeconds(-2), 52.23, 21.01, radar);
        await db.TrackPointAsync(track, now.AddSeconds(-1), 52.231, 21.011, radar);
        // A point from a resident's report is not a sensor point.
        await db.TrackPointAsync(track, now, 52.232, 21.012);

        await Service().RunTrackAssessmentAsync(track.Id, default);

        await classifier.DidNotReceiveWithAnyArgs().ClassifyTrackAsync(default!, default);
        Assert.False(await db.Classifications.AnyAsync());
    }

    [Fact]
    public async Task RunTrackAssessment_SavesClassificationUpdatesTrackAndRaisesAlert()
    {
        var station = await db.StationWithDevicesAsync(DeviceStatus.Online);
        var radar = station.Devices[0];
        var track = await db.TrackAsync();
        var now = DateTime.UtcNow;
        for (var i = 0; i < 3; i++)
        {
            await db.TrackPointAsync(track, now.AddSeconds(i), 52.24 + i * 0.001, 21.02, radar);
        }
        classifier.ClassifyTrackAsync(default!, default).ReturnsForAnyArgs(Suggestion(4, "drone"));

        await Service().RunTrackAssessmentAsync(track.Id, default);

        await classifier
            .Received(1)
            .ClassifyTrackAsync(
                Arg.Is<TrackThreatInput>(i => i.StationCount == 1),
                Arg.Any<CancellationToken>()
            );

        await using var check = database.NewContext();
        var ai = await check.Classifications.SingleAsync();
        Assert.Equal(track.Id, ai.TrackedObjectId);
        Assert.Equal((short)4, ai.ThreatLevel);

        var savedTrack = await check.TrackedObjects.SingleAsync();
        Assert.Equal((short)4, savedTrack.CurrentThreatLevel);
        Assert.Equal("drone", savedTrack.ObjectType);

        var alert = await check.Alerts.SingleAsync();
        Assert.Equal(track.Id, alert.TrackedObjectId);
        await hub.Clients.All.ReceivedWithAnyArgs().TrackUpdated(default!);
    }
}
