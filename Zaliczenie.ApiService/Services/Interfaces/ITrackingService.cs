using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface ITrackingService
{
    Task AssociateAsync(IReadOnlyList<SensorDetection> radarDetections, CancellationToken ct);
    Task MarkLostTracksAsync(TimeSpan silence, CancellationToken ct);
    Task NotifyTrackAsync(long trackId);
}
