namespace Zaliczenie.ApiService.Threats;

public sealed class ClassificationWorker(
    ClassificationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ClassificationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var reportId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ThreatAssessmentService>();
                await service.RunAiAssessmentAsync(reportId, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Klasyfikacja zgłoszenia {Id} nie powiodła się", reportId);
            }
        }
    }
}
