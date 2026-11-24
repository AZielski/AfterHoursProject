using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.Services.Interfaces;

public interface ILocationService
{
    Task<LocationResultDto> GetCurrentLocationAsync(
        bool allowCached,
        CancellationToken cancellationToken = default
    );
}
