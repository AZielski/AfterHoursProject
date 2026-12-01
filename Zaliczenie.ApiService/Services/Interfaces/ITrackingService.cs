using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface ITrackingService
{
    Task AssociateAsync(
        IReadOnlyList<SensorDetection> radarDetections,
        CancellationToken cancellationToken
    );
    Task MarkLostTracksAsync(TimeSpan silence, CancellationToken cancellationToken);
    Task NotifyTrackAsync(long trackId, CancellationToken cancellationToken);
}
