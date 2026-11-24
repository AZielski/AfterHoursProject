using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.Services;

public class LocationService(IGeolocation geolocation) : ILocationService
{
    private static readonly TimeSpan MaxCachedAge = TimeSpan.FromMinutes(1);
    private const double MaxCachedAccuracyMeters = 50;
    private static readonly TimeSpan MeasurementTimeout = TimeSpan.FromSeconds(15);

    public async Task<LocationResultDto> GetCurrentLocationAsync(
        bool allowCached,
        CancellationToken cancellationToken = default
    )
    {
        await EnsurePermissionAsync();

        try
        {
            if (allowCached)
            {
                var last = await geolocation.GetLastKnownLocationAsync();

                if (
                    last is not null
                    && DateTimeOffset.UtcNow - last.Timestamp < MaxCachedAge
                    && last.Accuracy is <= MaxCachedAccuracyMeters
                )
                {
                    return Map(last);
                }
            }

            var request = new GeolocationRequest(GeolocationAccuracy.High, MeasurementTimeout);
            var current = await geolocation.GetLocationAsync(request, cancellationToken);

            return current is not null
                ? Map(current)
                : throw new LocationUnavailableException(
                    "Nie udało się ustalić lokalizacji. Wyjdź na otwartą przestrzeń i spróbuj ponownie."
                );
        }
        catch (FeatureNotEnabledException)
        {
            throw new LocationUnavailableException(
                "Lokalizacja w telefonie jest wyłączona. Włącz ją i spróbuj ponownie."
            );
        }
        catch (FeatureNotSupportedException)
        {
            throw new LocationUnavailableException("To urządzenie nie obsługuje lokalizacji.");
        }
    }

    private static async Task EnsurePermissionAsync()
    {
        var status = await MainThread.InvokeOnMainThreadAsync(
            Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>
        );

        if (status == PermissionStatus.Granted)
        {
            return;
        }

        status = await MainThread.InvokeOnMainThreadAsync(
            Permissions.RequestAsync<Permissions.LocationWhenInUse>
        );

        if (status != PermissionStatus.Granted)
            throw new LocationUnavailableException(
                "Aplikacja nie ma dostępu do lokalizacji, a bez niej nie można wysłać zgłoszenia. "
                    + "Nadaj uprawnienie w ustawieniach aplikacji.",
                canOpenSettings: true
            );
    }

    private static LocationResultDto Map(Location location)
    {
        return new(
            location.Latitude,
            location.Longitude,
            location.Accuracy,
            location.Altitude,
            location.Timestamp.ToUniversalTime(),
            location.IsFromMockProvider
        );
    }
}
