using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class ReportRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetMine_ReturnsOnlyOwnReports_NewestFirst()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        var other = await db.UserAsync();
        var older = await db.ReportAsync(me, reportedAt: DateTime.UtcNow.AddHours(-2));
        var newer = await db.ReportAsync(me, reportedAt: DateTime.UtcNow.AddMinutes(-5));
        await db.ReportAsync(other);

        var result = (await new ReportRepository(db).GetMine(me.Id, default)).ToList();

        Assert.Equal([newer.Id, older.Id], result.Select(r => r.Id));
        Assert.All(result, r => Assert.Equal(nameof(ReportStatus.New), r.Status));
    }

    [Fact]
    public async Task GetDetails_OfAnotherUsersReport_ReturnsNull()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var owner = await db.UserAsync();
        var stranger = await db.UserAsync();
        var report = await db.ReportAsync(owner);

        var result = await new ReportRepository(db).GetDetails(report.Id, stranger.Id, default);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetDetails_OwnReport_ContainsHistoryNewestFirstAndMedia()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var owner = await db.UserAsync();
        var report = await db.ReportAsync(owner, status: ReportStatus.UnderReview);
        var media = await db.MediaAsync(report);
        db.ReportStatusHistory.AddRange(
            new ReportStatusHistory
            {
                ReportId = report.Id,
                NewStatus = ReportStatus.New,
                ChangedAt = DateTime.UtcNow.AddMinutes(-10),
            },
            new ReportStatusHistory
            {
                ReportId = report.Id,
                OldStatus = ReportStatus.New,
                NewStatus = ReportStatus.UnderReview,
                ChangedAt = DateTime.UtcNow,
                Comment = "Sprawdzam",
            }
        );
        await db.SaveChangesAsync();

        var result = await new ReportRepository(db).GetDetails(report.Id, owner.Id, default);

        Assert.NotNull(result);
        Assert.Equal(
            [nameof(ReportStatus.UnderReview), nameof(ReportStatus.New)],
            result.History.Select(h => h.Status)
        );
        Assert.Equal(media.Id, Assert.Single(result.Media).Id);
    }

    [Fact]
    public async Task GetDuplicate_MatchesOnlySameReporterAndClientReportId()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        var other = await db.UserAsync();
        var clientId = Guid.NewGuid();
        var mine = await db.ReportAsync(me, clientReportId: clientId);
        var repository = new ReportRepository(db);

        Assert.Equal(mine.Id, (await repository.GetDuplicate(me.Id, clientId, default))?.Id);
        Assert.Null(await repository.GetDuplicate(other.Id, clientId, default));
        Assert.Null(await repository.GetDuplicate(me.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Add_SavesReportWithMediaAndHistory()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        var report = new Report
        {
            ReporterId = me.Id,
            ReportedAt = DateTime.UtcNow,
            Latitude = 52.1,
            Longitude = 21.1,
        };
        report.StatusHistory.Add(new ReportStatusHistory { NewStatus = ReportStatus.New });
        report.MediaFiles.Add(
            new MediaFile
            {
                MediaType = MediaKind.Photo,
                MimeType = "image/png",
                StorageUri = "local://x",
                Sha256 = new string('b', 64),
                EncryptionKeyId = "test",
            }
        );

        var saved = await new ReportRepository(db).Add(report);

        await using var check = database.NewContext();
        var loaded = await check
            .Reports.Include(r => r.MediaFiles)
            .Include(r => r.StatusHistory)
            .SingleAsync(r => r.Id == saved.Id);
        Assert.Single(loaded.MediaFiles);
        Assert.Single(loaded.StatusHistory);
        Assert.NotEqual(default, loaded.ReceivedAt);
    }

    [Fact]
    public async Task GetPendingCount_CountsNewAndUnderReviewOnly()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        await db.ReportAsync(me, ReportStatus.New);
        await db.ReportAsync(me, ReportStatus.UnderReview);
        await db.ReportAsync(me, ReportStatus.Confirmed);
        await db.ReportAsync(me, ReportStatus.Rejected);

        Assert.Equal(2, await new ReportRepository(db).GetPendingCount(default));
    }

    [Fact]
    public async Task GetByStatus_GroupsReportsByStatus()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        await db.ReportAsync(me, ReportStatus.New);
        await db.ReportAsync(me, ReportStatus.New);
        await db.ReportAsync(me, ReportStatus.Closed);

        var result = (await new ReportRepository(db).GetByStatus(default)).ToDictionary(
            s => s.ReportStatus,
            s => s.Count
        );

        Assert.Equal(2, result[ReportStatus.New]);
        Assert.Equal(1, result[ReportStatus.Closed]);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetPerHourReports_GroupsByHourFromGivenTime()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync();
        var hour = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        await db.ReportAsync(me, reportedAt: hour.AddMinutes(5));
        await db.ReportAsync(me, reportedAt: hour.AddMinutes(50));
        await db.ReportAsync(me, reportedAt: hour.AddHours(1).AddMinutes(1));
        await db.ReportAsync(me, reportedAt: hour.AddHours(-3)); // before "from"

        var result = await new ReportRepository(db).GetPerHourReports(hour, default);

        Assert.Equal(2, result.Single(r => r.Hour == 10).Count);
        Assert.Equal(1, result.Single(r => r.Hour == 11).Count);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetDecisionTimeInMinutes_UsesFirstStaffDecision_IgnoresSystemEntry()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();
        var operatorUser = await db.UserAsync(role: UserRole.Operator);
        var decided = await db.ReportAsync(resident);
        await db.ReportAsync(resident); // no decision yet → not counted

        db.ReportStatusHistory.AddRange(
            new ReportStatusHistory // system entry at creation, no ChangedById
            {
                ReportId = decided.Id,
                NewStatus = ReportStatus.New,
                ChangedAt = decided.ReceivedAt,
            },
            new ReportStatusHistory
            {
                ReportId = decided.Id,
                NewStatus = ReportStatus.UnderReview,
                ChangedById = operatorUser.Id,
                ChangedAt = decided.ReceivedAt.AddMinutes(12),
            },
            new ReportStatusHistory
            {
                ReportId = decided.Id,
                NewStatus = ReportStatus.Confirmed,
                ChangedById = operatorUser.Id,
                ChangedAt = decided.ReceivedAt.AddMinutes(40),
            }
        );
        await db.SaveChangesAsync();

        var result = await new ReportRepository(db).GetDecisionTimeInMinutes(
            DateTime.UtcNow.AddHours(-1),
            default
        );

        Assert.Equal(12, Assert.Single(result), precision: 3);
    }

    [Fact]
    public async Task GetForPanel_IncludesReporterAndMedia_LatestFirst_RespectsTake()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var me = await db.UserAsync(displayName: "Jan Kowalski");
        var first = await db.ReportAsync(me);
        await db.MediaAsync(first);
        var second = await db.ReportAsync(me);

        var result = (await new ReportRepository(db).GetForPanel(take: 1)).ToList();

        var only = Assert.Single(result);
        Assert.Equal(second.Id, only.Id);
        Assert.Equal("Jan Kowalski", only.Reporter.DisplayName);
    }
}
