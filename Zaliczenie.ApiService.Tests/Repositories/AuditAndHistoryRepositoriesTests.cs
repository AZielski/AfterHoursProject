using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class AuditAndHistoryRepositoriesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AddAuditLog_ForMediaView_SavesActionEntityAndReportId()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var staff = await db.UserAsync(role: UserRole.Operator);

        await new AuditLogRepository(db).AddAuditLog(
            mediaId: 15,
            reportId: 7,
            staffId: staff.Id,
            default
        );

        await using var check = database.NewContext();
        var entry = await check.AuditLog.SingleAsync();
        Assert.Equal("view_media", entry.Action);
        Assert.Equal("media_file", entry.EntityType);
        Assert.Equal("15", entry.EntityId);
        Assert.Equal(staff.Id, entry.UserId);
        Assert.Equal(
            7,
            JsonDocument.Parse(entry.Details!).RootElement.GetProperty("reportId").GetInt64()
        );
        Assert.NotEqual(default, entry.OccurredAt); // database default now()
    }

    [Fact]
    public async Task AddAuditLog_Entity_IsSaved()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();

        await new AuditLogRepository(db).AddAuditLog(
            new AuditLog
            {
                Action = "block_user",
                EntityType = "user",
                EntityId = "abc",
            },
            default
        );

        await using var check = database.NewContext();
        Assert.Equal("block_user", (await check.AuditLog.SingleAsync()).Action);
    }

    [Fact]
    public async Task ReportStatusHistory_Add_SavesEntry()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        IReportStatusHistoryRepository repository = new ReportStatusHistoryRepository(db);

        await repository.Add(
            new ReportStatusHistory
            {
                ReportId = report.Id,
                OldStatus = ReportStatus.New,
                NewStatus = ReportStatus.UnderReview,
                Comment = "Weryfikacja",
            },
            default
        );

        await using var check = database.NewContext();
        var entry = await check.ReportStatusHistory.SingleAsync(h => h.ReportId == report.Id);
        Assert.Equal(ReportStatus.UnderReview, entry.NewStatus);
        Assert.Equal("Weryfikacja", entry.Comment);
    }
}
