using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class MediaRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetMediaById_OwnerGetsOwnMedia()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var owner = await db.UserAsync();
        var report = await db.ReportAsync(owner);
        var media = await db.MediaAsync(report);

        var result = await new MediaRepository(db).GetMediaById(
            report.Id,
            media.Id,
            isStaff: false,
            owner.Id,
            default
        );

        Assert.Equal(media.Id, result?.Id);
    }

    [Fact]
    public async Task GetMediaById_OtherResident_GetsNothing_StaffGetsIt()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        var media = await db.MediaAsync(report);
        var stranger = await db.UserAsync();
        var repository = new MediaRepository(db);

        Assert.Null(
            await repository.GetMediaById(report.Id, media.Id, false, stranger.Id, default)
        );
        Assert.NotNull(
            await repository.GetMediaById(report.Id, media.Id, true, stranger.Id, default)
        );
    }

    [Fact]
    public async Task GetMediaById_MediaOfDifferentReport_ReturnsNull()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var owner = await db.UserAsync();
        var report = await db.ReportAsync(owner);
        var otherReport = await db.ReportAsync(owner);
        var media = await db.MediaAsync(otherReport);

        var result = await new MediaRepository(db).GetMediaById(
            report.Id,
            media.Id,
            true,
            owner.Id,
            default
        );

        Assert.Null(result);
    }
}
