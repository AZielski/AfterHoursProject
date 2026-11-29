using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class CountRepositoriesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AlertRepository_CountsOpenAndUnacknowledgedAlerts()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();

        async Task NewAlert(bool acknowledged, bool resolved) =>
            await db.AlertAsync(
                await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3),
                acknowledged,
                resolved
            );

        await NewAlert(acknowledged: false, resolved: false);
        await NewAlert(acknowledged: false, resolved: false);
        await NewAlert(acknowledged: true, resolved: false);
        await NewAlert(acknowledged: true, resolved: true);

        var repository = new AlertRepository(db);

        Assert.Equal(3, await repository.GetOngoingCount(default));
        Assert.Equal(2, await repository.GetUnpickedCount(default));
    }

    [Fact]
    public async Task DevicesRepository_CountsAllAndOnlineDevices()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        await db.StationWithDevicesAsync(
            DeviceStatus.Online,
            DeviceStatus.Online,
            DeviceStatus.Fault
        );
        await db.StationWithDevicesAsync(DeviceStatus.Offline);

        var repository = new DevicesRepository(db);

        Assert.Equal(4, await repository.GetTotalDevices(default));
        Assert.Equal(2, await repository.GetOnlineDevices(default));
    }

    [Fact]
    public async Task TrackedObjectRepository_ActiveCountExcludesLostTracks()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        await db.TrackAsync(TrackedObjectStatus.Active);
        await db.TrackAsync(TrackedObjectStatus.Landed);
        await db.TrackAsync(TrackedObjectStatus.Lost);

        Assert.Equal(2, await new TrackedObjectRepository(db).GetActiveCount(default));
    }
}
