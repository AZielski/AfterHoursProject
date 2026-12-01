using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services.Interfaces;

public interface IIotService
{
    Task<IotServiceResultStatus> TryReceive(
        EncryptedEnvelope data,
        CancellationToken cancellationToken
    );
    Task<List<DeviceHealthDto>> GetHealth(int id, int? take, CancellationToken cancellationToken);
    Task<List<StationDto>> GetStations(CancellationToken cancellationToken);
    Task<List<TrackDto>> GetTracks(int minutes, CancellationToken cancellationToken);
    Task<List<ClassificationDto>> GetTracksClassifications(
        long id,
        CancellationToken cancellationToken
    );
    Task<List<IotDeviceDto>> GetDevices(CancellationToken cancellationToken);
}
