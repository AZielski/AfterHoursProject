using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IMediaRepository
{
    Task<MediaFile?> GetMediaById(
        long mediaId,
        bool isStaff,
        Guid myId,
        CancellationToken cancellationToken
    );
}
