using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class AlertRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetById_ReturnsAlertOrNull()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var alert = await db.AlertAsync(
            await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 3)
        );
        var repository = new AlertRepository(db);

        Assert.Equal(alert.Id, (await repository.GetById(alert.Id, default))?.Id);
        Assert.Null(await repository.GetById(alert.Id + 1000, default));
    }

    [Fact]
    public async Task GetOpen_ReturnsNewAndAcknowledged_WithClassificationLoaded()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var seed = database.NewContext();
        var report = await seed.ReportAsync(await seed.UserAsync());
        var ai = await seed.AiClassificationAsync(report, level: 3);
        var fresh = await seed.AlertAsync(ai);
        var acknowledged = await seed.AlertAsync(ai, acknowledged: true);
        await seed.AlertAsync(ai, resolved: true);

        // New context: nothing tracked, so Classification is only there if it is included.
        await using var db = database.NewContext();
        var open = (await new AlertRepository(db).GetOpen(default)).ToList();

        Assert.Equal([fresh.Id, acknowledged.Id], open.Select(a => a.Id).Order());
        Assert.All(open, a => Assert.Equal(report.Id, a.Classification.ReportId));
    }

    [Fact]
    public async Task GetDto_FromReport_MapsReportLocationSourceAndAcknowledgingUser()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var seed = database.NewContext();
        var report = await seed.ReportAsync(await seed.UserAsync());
        var officer = await seed.UserAsync(displayName: "Piotr Oficer", role: UserRole.Officer);
        var alert = await seed.AlertAsync(
            await seed.AiClassificationAsync(report, level: 4),
            acknowledged: true
        );
        alert.AcknowledgedById = officer.Id;
        await seed.SaveChangesAsync();

        await using var db = database.NewContext();
        var dto = await new AlertRepository(db).GetDto(alert.Id, default);

        Assert.NotNull(dto);
        Assert.Equal(alert.Id, dto.Id);
        Assert.Equal(report.Id, dto.ReportId);
        Assert.Equal(3, dto.ThreatLevel);
        Assert.Equal("Acknowledged", dto.Status);
        Assert.Equal("Ai", dto.Source);
        Assert.Equal("Piotr Oficer", dto.AcknowledgedBy);
        Assert.Equal(report.Latitude, dto.Latitude);
        Assert.Equal(report.Longitude, dto.Longitude);
        Assert.Null(dto.TrackedObjectId);
    }

    [Fact]
    public async Task GetDto_FromTrack_UsesLastTrackPointAndTrackId()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var seed = database.NewContext();
        var track = await seed.TrackAsync();
        var now = DateTime.UtcNow;
        await seed.TrackPointAsync(track, now.AddMinutes(-2), 52.10, 21.10);
        await seed.TrackPointAsync(track, now, 52.30, 21.30);
        await seed.TrackPointAsync(track, now.AddMinutes(-1), 52.20, 21.20);
        var alert = await seed.AlertAsync(await seed.AiClassificationAsync(track: track, level: 4));

        await using var db = database.NewContext();
        var dto = await new AlertRepository(db).GetDto(alert.Id, default);

        Assert.NotNull(dto);
        Assert.Null(dto.ReportId);
        Assert.Equal(52.30, dto.Latitude);
        Assert.Equal(21.30, dto.Longitude);
        Assert.Equal(track.Id, dto.TrackedObjectId);
        Assert.Null(dto.AcknowledgedBy);
    }

    [Fact]
    public async Task GetDto_UnknownId_ReturnsNull()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();

        Assert.Null(await new AlertRepository(db).GetDto(12345, default));
    }

    [Fact]
    public async Task GetDtos_OpenOnlyFiltersClosed_AndSortsNewestFirst()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var ai = await db.AiClassificationAsync(
            await db.ReportAsync(await db.UserAsync()),
            level: 3
        );
        var older = await db.AlertAsync(ai);
        var newer = await db.AlertAsync(ai, acknowledged: true);
        var closed = await db.AlertAsync(ai, resolved: true);
        var now = DateTime.UtcNow;
        older.CreatedAt = now.AddMinutes(-10);
        newer.CreatedAt = now.AddMinutes(-5);
        closed.CreatedAt = now;
        await db.SaveChangesAsync();
        var repository = new AlertRepository(db);

        var open = await repository.GetDtos(openOnly: true, default);
        var all = await repository.GetDtos(openOnly: false, default);

        Assert.Equal([newer.Id, older.Id], open.Select(a => a.Id));
        Assert.Equal([closed.Id, newer.Id, older.Id], all.Select(a => a.Id));
    }
}
