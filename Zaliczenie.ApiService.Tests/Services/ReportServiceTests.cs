using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.ApiService.Tests.TestInfrastructure;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Services;

/// <summary>
/// Repositories, storage, queue and SignalR are substitutes. The database is only used by
/// <see cref="CurrentUserService"/>, which creates the logged-in user's row.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class ReportServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly byte[] Photo = Encoding.UTF8.GetBytes("not really a png");
    private static readonly string[] ClosedOnly = ["Closed"];

    private readonly IReportRepository reports = Substitute.For<IReportRepository>();
    private readonly IMediaStorage storage = Substitute.For<IMediaStorage>();
    private readonly IMediaRepository media = Substitute.For<IMediaRepository>();
    private readonly IAuditLogRepository audit = Substitute.For<IAuditLogRepository>();
    private readonly IClassificationRepository classifications =
        Substitute.For<IClassificationRepository>();
    private readonly IClassificationQueue queue = Substitute.For<IClassificationQueue>();
    private readonly IHubContext<ReportsHub, IReportsHubClient> hub = Substitute.For<
        IHubContext<ReportsHub, IReportsHubClient>
    >();
    private readonly IReportStatusHistoryRepository history =
        Substitute.For<IReportStatusHistoryRepository>();

    private AppDbContext db = null!;

    public async Task InitializeAsync()
    {
        db = (await postgres.CreateDatabaseAsync()).NewContext();

        reports.GetForPanel(default).ReturnsForAnyArgs([]);
        reports.Add(Arg.Any<Report>()).Returns(call => call.Arg<Report>());
        storage
            .SaveAsync(default!, default!, default)
            .ReturnsForAnyArgs(
                new StoredMediaDto("local://photo.png", Photo.Length, Sha256(Photo))
            );
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
    }

    private ReportService Service()
    {
        return new(
            reports,
            storage,
            media,
            audit,
            classifications,
            queue,
            hub,
            history,
            NullLogger<ReportService>.Instance
        );
    }

    private CurrentUserService Resident()
    {
        return TestCurrentUser.Create(db, roles: AuthRoles.Resident);
    }

    private CurrentUserService Operator()
    {
        return TestCurrentUser.Create(db, name: "Anna Operator", roles: AuthRoles.Operator);
    }

    private static string Sha256(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static string Metadata(
        Guid? clientId = null,
        DateTime? capturedAt = null,
        string? sha = null,
        string? description = "Dron nad blokiem"
    )
    {
        var now = DateTime.UtcNow;
        return JsonSerializer.Serialize(
            new CreateReportMetadata(
                clientId ?? Guid.NewGuid(),
                capturedAt ?? now,
                52.2297,
                21.0122,
                5,
                null,
                now,
                false,
                description,
                sha ?? Sha256(Photo),
                null,
                "Pixel",
                "1.0"
            ),
            JsonSerializerOptions.Web
        );
    }

    private static FormFile File(byte[]? content = null, string contentType = "image/png")
    {
        content ??= Photo;
        return new FormFile(new MemoryStream(content), 0, content.Length, "file", "photo")
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
    }

    [Fact]
    public async Task TryCreateReport_InvalidJson_ReturnsReason()
    {
        var (data, reason) = await Service()
            .TryCreateReport("{ nie json", File(), Resident(), default);

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.IncorrectMetadataFormat, reason);
        await reports.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task TryCreateReport_CapturedInFuture_IsRejected()
    {
        var (data, reason) = await Service()
            .TryCreateReport(
                Metadata(capturedAt: DateTime.UtcNow.AddHours(1)),
                File(),
                Resident(),
                default
            );

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.IncorrectMetadataFormat, reason);
    }

    [Fact]
    public async Task TryCreateReport_OlderThan24Hours_IsRejected()
    {
        var (data, reason) = await Service()
            .TryCreateReport(
                Metadata(capturedAt: DateTime.UtcNow.AddDays(-2)),
                File(),
                Resident(),
                default
            );

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.IncorrectMetadataFormat, reason);
    }

    [Fact]
    public async Task TryCreateReport_TooLongDescriptionAndBadChecksum_ReportsBothErrors()
    {
        var (data, reason) = await Service()
            .TryCreateReport(
                Metadata(description: new string('x', 501), sha: "abc"),
                File(),
                Resident(),
                default
            );

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.IncorrectMetadataFormat, reason);
    }

    [Fact]
    public async Task TryCreateReport_EmptyFile_IsRejected()
    {
        var (data, reason) = await Service()
            .TryCreateReport(Metadata(), File([]), Resident(), default);

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.FileIsEmpty, reason);
        await storage.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!, default);
    }

    [Fact]
    public async Task TryCreateReport_UnsupportedContentType_IsRejected()
    {
        var (data, reason) = await Service()
            .TryCreateReport(Metadata(), File(contentType: "application/pdf"), Resident(), default);

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.UnhandledFileFormat, reason);
    }

    [Fact]
    public async Task TryCreateReport_ChecksumDiffersFromStoredFile_DeletesFileAndRejects()
    {
        var (data, reason) = await Service()
            .TryCreateReport(Metadata(sha: new string('0', 64)), File(), Resident(), default);

        Assert.Null(data);
        Assert.Equal(ReportServiceResultStatus.ControlSumDoesNotMatch, reason);
        await storage.Received(1).DeleteAsync("local://photo.png", Arg.Any<CancellationToken>());
        await reports.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task TryCreateReport_SameClientReportIdAgain_ReturnsExistingWithoutSaving()
    {
        var existing = new Report
        {
            Id = 42,
            Status = ReportStatus.UnderReview,
            ReceivedAt = DateTime.UtcNow,
        };
        reports.GetDuplicate(default, default, default).ReturnsForAnyArgs(existing);

        var (data, reason) = await Service()
            .TryCreateReport(Metadata(), File(), Resident(), default);

        Assert.Equal(ReportServiceResultStatus.OK, reason);
        Assert.Equal(42, data!.Id);
        Assert.True(data.AlreadyExisted);
        await storage.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!, default);
        await reports.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task TryCreateReport_Valid_SavesReportWithMediaAndHistory_AndQueuesClassification()
    {
        var clientId = Guid.NewGuid();
        var currentUser = Resident();

        var (data, reason) = await Service()
            .TryCreateReport(
                Metadata(clientId, description: "  dron  "),
                File(),
                currentUser,
                default
            );

        Assert.Equal(ReportServiceResultStatus.OK, reason);
        Assert.False(data!.AlreadyExisted);
        Assert.Equal(nameof(ReportStatus.New), data.Status);

        var me = await currentUser.GetOrCreateAsync();
        await reports
            .Received(1)
            .Add(
                Arg.Is<Report>(r =>
                    r.ReporterId == me.Id
                    && r.ClientReportId == clientId
                    && r.Description == "dron"
                    && r.MediaFiles.Single().MediaType == MediaKind.Photo
                    && r.MediaFiles.Single().StorageUri == "local://photo.png"
                    && r.StatusHistory.Single().NewStatus == ReportStatus.New
                )
            );
        await queue.ReceivedWithAnyArgs(1).EnqueueAsync(default, default);
    }

    [Fact]
    public async Task TryCreateReport_SavingFails_DeletesStoredFileAndRethrows()
    {
        reports
            .Add(Arg.Any<Report>())
            .Returns<Report>(_ => throw new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service().TryCreateReport(Metadata(), File(), Resident(), default)
        );

        await storage.Received(1).DeleteAsync("local://photo.png", Arg.Any<CancellationToken>());
        await queue.DidNotReceiveWithAnyArgs().EnqueueAsync(default, default);
    }

    private static ChangeReportStatusRequest Change(
        ReportStatus expected,
        ReportStatus next,
        string? comment = "Uzasadnienie"
    ) => new(expected.ToString(), next.ToString(), comment);

    [Fact]
    public async Task ChangeStatus_UnknownStatusName_ReturnsError()
    {
        var error = await Service()
            .ChangeStatus(
                1,
                new ChangeReportStatusRequest("New", "Wymyślony", null),
                Operator(),
                default
            );

        Assert.Equal(ReportServiceResultStatus.UknownStatus, error);
        await reports.DidNotReceiveWithAnyArgs().GetById(default, default);
    }

    [Fact]
    public async Task ChangeStatus_ReportNotFound_ReturnsError()
    {
        var error = await Service()
            .ChangeStatus(
                1,
                Change(ReportStatus.New, ReportStatus.UnderReview),
                Operator(),
                default
            );

        Assert.Equal(ReportServiceResultStatus.NotFound, error);
    }

    [Fact]
    public async Task ChangeStatus_StatusChangedInTheMeantime_ReturnsConflictMessage()
    {
        reports
            .GetById(1, default)
            .ReturnsForAnyArgs(new Report { Id = 1, Status = ReportStatus.UnderReview });

        var error = await Service()
            .ChangeStatus(
                1,
                Change(ReportStatus.New, ReportStatus.UnderReview),
                Operator(),
                default
            );

        Assert.Equal(ReportServiceResultStatus.ChangedInMeantime, error);
        await history.DidNotReceiveWithAnyArgs().Add(default!, default);
    }

    [Fact]
    public async Task ChangeStatus_ForbiddenTransition_ReturnsError()
    {
        reports
            .GetById(1, default)
            .ReturnsForAnyArgs(new Report { Id = 1, Status = ReportStatus.New });

        var error = await Service()
            .ChangeStatus(1, Change(ReportStatus.New, ReportStatus.Closed), Operator(), default);

        Assert.Equal(ReportServiceResultStatus.CannotTransition, error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ChangeStatus_DecisionWithoutComment_ReturnsError(string? comment)
    {
        reports
            .GetById(1, default)
            .ReturnsForAnyArgs(new Report { Id = 1, Status = ReportStatus.UnderReview });

        var error = await Service()
            .ChangeStatus(
                1,
                Change(ReportStatus.UnderReview, ReportStatus.Rejected, comment),
                Operator(),
                default
            );

        Assert.Equal(ReportServiceResultStatus.RequiredDescription, error);
        await history.DidNotReceiveWithAnyArgs().Add(default!, default);
    }

    [Fact]
    public async Task ChangeStatus_TakingIntoReview_DoesNotRequireComment()
    {
        reports
            .GetById(1, default)
            .ReturnsForAnyArgs(new Report { Id = 1, Status = ReportStatus.New });

        var error = await Service()
            .ChangeStatus(
                1,
                Change(ReportStatus.New, ReportStatus.UnderReview, comment: null),
                Operator(),
                default
            );

        Assert.Equal(ReportServiceResultStatus.OK, error);
    }

    [Fact]
    public async Task ChangeStatus_Valid_UpdatesReport_SavesHistoryAndAudit_NotifiesPanel()
    {
        var report = new Report { Id = 7, Status = ReportStatus.UnderReview };
        reports.GetById(7, default).ReturnsForAnyArgs(report);
        var currentUser = Operator();

        var error = await Service()
            .ChangeStatus(
                7,
                Change(ReportStatus.UnderReview, ReportStatus.Confirmed, "  potwierdzone  "),
                currentUser,
                default
            );

        Assert.Equal(ReportServiceResultStatus.OK, error);
        Assert.Equal(ReportStatus.Confirmed, report.Status);

        var me = await currentUser.GetOrCreateAsync();
        await history
            .Received(1)
            .Add(
                Arg.Is<ReportStatusHistory>(h =>
                    h.ReportId == 7
                    && h.OldStatus == ReportStatus.UnderReview
                    && h.NewStatus == ReportStatus.Confirmed
                    && h.ChangedById == me.Id
                    && h.Comment == "potwierdzone"
                ),
                Arg.Any<CancellationToken>()
            );
        await audit
            .Received(1)
            .AddAuditLog(
                Arg.Is<AuditLog>(a => a.Action == "change_report_status" && a.EntityId == "7"),
                Arg.Any<CancellationToken>()
            );
        await hub
            .Clients.All.Received(1)
            .ReportStatusChanged(
                Arg.Is<ReportStatusChangedEvent>(e =>
                    e.Id == 7
                    && e.Status == "Confirmed"
                    && e.AllowedNextStatuses.SequenceEqual(ClosedOnly)
                    && e.ChangedBy == "Anna Operator"
                )
            );
    }

    [Fact]
    public async Task GetMedia_StaffViewingMedia_IsAudited()
    {
        var file = new MediaFile
        {
            Id = 3,
            MimeType = "image/png",
            StorageUri = "local://x",
            Sha256 = "",
            EncryptionKeyId = "",
        };
        media
            .GetMediaById(10, 3, true, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(file);
        storage
            .OpenReadAsync("local://x", Arg.Any<CancellationToken>())
            .Returns(new MemoryStream(Photo));

        var result = await Service().GetMedia(10, 3, Operator(), default);

        Assert.Equal("image/png", result!.Value.mimeType);
        await audit.Received(1).AddAuditLog(3, 10, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMedia_ResidentViewingOwnMedia_IsNotAudited_AndMissingMediaReturnsNull()
    {
        var service = Service();

        Assert.Null(await service.GetMedia(10, 3, Resident(), default));
        await media
            .Received(1)
            .GetMediaById(10, 3, false, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await audit.DidNotReceiveWithAnyArgs().AddAuditLog(0, 0, default, default);
    }
}
