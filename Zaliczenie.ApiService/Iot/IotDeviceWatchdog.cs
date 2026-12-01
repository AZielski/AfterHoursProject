using Zaliczenie.ApiService.Services.Interfaces;

namespace Zaliczenie.ApiService.Iot;

public sealed class DeviceWatchdog(
    IServiceScopeFactory scopeFactory,
    ILogger<DeviceWatchdog> logger
) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(60);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope
                    .ServiceProvider.GetRequiredService<IotIngestionService>()
                    .MarkSilentDevicesAsync(SilenceLimit, stoppingToken);

                await scope
                    .ServiceProvider.GetRequiredService<ITrackingService>()
                    .MarkLostTracksAsync(TimeSpan.FromSeconds(20), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Strażnik IoT: błąd sprawdzania urządzeń");
            }
        }
    }
}
