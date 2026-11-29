using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class MediaRepository(AppDbContext ctx) : RepositoryBase<MediaFile>(ctx), IMediaRepository
{
    public async Task<MediaFile?> GetMediaById(
        long reportId,
        long mediaId,
        bool isStaff,
        Guid myId,
        CancellationToken cancellationToken
    )
    {
        return await Table
            .Where(m =>
                m.Id == mediaId
                && m.ReportId == reportId
                && (isStaff || m.Report!.ReporterId == myId)
            )
            .SingleOrDefaultAsync(cancellationToken);
    }
}
