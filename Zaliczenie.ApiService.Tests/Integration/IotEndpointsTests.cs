using Zaliczenie.ApiService.Tests.Integration.Infrastructure;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Tests.Integration;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class IotEndpointsTests(ApiFactory api)
{
    private const string Station = "bs-99";
    private const string Radar = "bs-99-radar";

    private static EncryptedEnvelope Seal<T>(T payload, string sender, string messageType) =>
        IotEnvelopeCrypto.Seal(
            payload,
            sender,
            messageType,
            ApiFactory.IotMasterKey,
            DateTime.UtcNow
        );

    private static DeviceHealth Health() =>
        new(
            TestedAtUtc: DateTime.UtcNow,
            Status: "Ok",
            PowerOk: true,
            TemperatureC: 21.5,
            LatencyMs: 12,
            ErrorCode: null,
            Details: null
        );

    private static async Task RegisterStationAsync(HttpClient client)
    {
        var registration = new StationRegistration(
            StationCode: Station,
            Name: "Stacja testowa",
            Latitude: 52.2297,
            Longitude: 21.0122,
            AltitudeM: null,
            Devices: [new DeviceRegistration(Radar, "Radar", "Test", "R-1", "drv", "1.0", "1.0")]
        );

        var response = await client.PostAsJsonAsync(
            "/iot/messages",
            Seal(registration, Station, IotMessageTypes.Register)
        );
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_ValidEnvelope_Accepted()
    {
        var client = api.CreateClient();
        await RegisterStationAsync(client);

        var resp = await client.PostAsJsonAsync(
            "/iot/messages",
            Seal(Health(), Radar, IotMessageTypes.Health)
        );
        Assert.True(resp.IsSuccessStatusCode, await resp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_TamperedEnvelope_Rejected()
    {
        var env = Seal(Health(), Radar, IotMessageTypes.Health);
        var ciphertext = Convert.FromBase64String(env.Ciphertext);
        ciphertext[^1] ^= 0x01;
        var tampered = env with { Ciphertext = Convert.ToBase64String(ciphertext) };

        var resp = await api.CreateClient().PostAsJsonAsync("/iot/messages", tampered);
        Assert.False(resp.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Health_SameEnvelopeTwice_SecondRejectedAsReplay()
    {
        var client = api.CreateClient();
        await RegisterStationAsync(client);
        var env = Seal(Health(), Radar, IotMessageTypes.Health);

        var first = await client.PostAsJsonAsync("/iot/messages", env);
        var replay = await client.PostAsJsonAsync("/iot/messages", env);

        Assert.True(first.IsSuccessStatusCode);
        Assert.False(replay.IsSuccessStatusCode);
    }
}
