using Zaliczenie.ApiService.Services.Interfaces;

namespace Zaliczenie.ApiService.Threats;

public sealed class ClassificationWorker(
    ClassificationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ClassificationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<IThreatService>();

                if (job.ReportId is { } reportId)
                {
                    await service.RunAiAssessmentAsync(reportId, stoppingToken);
                }
                else if (job.TrackId is { } trackId)
                {
                    await service.RunTrackAssessmentAsync(trackId, stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Klasyfikacja {Job} nie powiodła się", job);
            }
        }
    }
}
