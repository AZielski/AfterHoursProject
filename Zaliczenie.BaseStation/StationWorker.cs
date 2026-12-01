using Microsoft.Extensions.Options;
using Zaliczenie.BaseStation.Drivers;
using Zaliczenie.BaseStation.Drivers.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation;

public sealed class StationWorker(
    DriverRegistry registry,
    IotUplinkClient uplink,
    IOptions<StationOptions> options,
    ILogger<StationWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var station = options.Value;
        var drivers = registry.CreateDrivers();

        await RegisterAsync(station, drivers, stoppingToken);

        var loops = drivers
            .Select(driver => TelemetryLoopAsync(driver, stoppingToken))
            .Append(HealthLoopAsync(drivers, stoppingToken));

        await Task.WhenAll(loops);
    }

    private async Task RegisterAsync(
        StationOptions station,
        IReadOnlyList<ISensorDriver> drivers,
        CancellationToken ct
    )
    {
        var registration = new StationRegistration(
            station.Code,
            station.Name,
            station.Latitude,
            station.Longitude,
            station.AltitudeM,
            [.. drivers.Select(d => d.Describe())]
        );

        var delay = TimeSpan.FromSeconds(2);

        while (!await uplink.SendAsync(station.Code, IotMessageTypes.Register, registration, ct))
        {
            logger.LogWarning(
                "Rejestracja stacji {Code} nieudana — ponowienie za {Seconds:F0} s",
                station.Code,
                delay.TotalSeconds
            );

            await Task.Delay(delay, ct);
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Stacja {Code} ({Name}) zarejestrowana w centrum: {Count} urządzeń",
                station.Code,
                station.Name,
                drivers.Count
            );
        }
    }

    private async Task TelemetryLoopAsync(ISensorDriver driver, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(driver.ReadInterval);

        while (await timer.WaitForNextTickAsync(ct))
        {
            if (!driver.IsPowered)
            {
                continue;
            }

            try
            {
                var telemetry = await driver.ReadAsync(ct);
                await uplink.SendAsync(
                    driver.SerialNumber,
                    IotMessageTypes.Telemetry,
                    telemetry,
                    ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Odczyt z {Serial} nie powiódł się", driver.SerialNumber);
            }
        }
    }

    private async Task HealthLoopAsync(IReadOnlyList<ISensorDriver> drivers, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(HealthInterval);
        do
        {
            foreach (var driver in drivers)
            {
                try
                {
                    var health = await driver.SelfTestAsync(ct);
                    await uplink.SendAsync(driver.SerialNumber, IotMessageTypes.Health, health, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Autotest {Serial} nie powiódł się", driver.SerialNumber);
                }
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
