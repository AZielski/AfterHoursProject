using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Data;

public static class TrackQueries
{
    public static async Task<List<TrackDto>> LoadAsync(
        IQueryable<TrackedObject> query,
        CancellationToken cancellationToken
    )
    {
        var rows = await query
            .Select(t => new
            {
                t.Id,
                t.Status,
                t.ObjectType,
                t.CurrentThreatLevel,
                t.FirstSeenAt,
                t.LastSeenAt,
                Points = t
                    .TrackPoints.OrderBy(p => p.ObservedAt)
                    .Select(p => new
                    {
                        p.Latitude,
                        p.Longitude,
                        p.AltitudeM,
                        p.SpeedMps,
                        p.HeadingDeg,
                    })
                    .ToList(),
                Stations = t
                    .TrackPoints.Where(p => p.Detection != null)
                    .Select(p => p.Detection!.Device.BaseStation.Code)
                    .Distinct()
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Where(r => r.Points.Count > 0)
                .Select(r =>
                {
                    var last = r.Points[^1];
                    return new TrackDto(
                        r.Id,
                        r.Status.ToString(),
                        r.ObjectType,
                        r.CurrentThreatLevel,
                        r.FirstSeenAt,
                        r.LastSeenAt,
                        last.Latitude,
                        last.Longitude,
                        last.AltitudeM,
                        last.SpeedMps,
                        last.HeadingDeg,
                        r.Points.Count,
                        r.Stations,
                        r.Points.Select(p => new[] { p.Latitude, p.Longitude }).ToList()
                    );
                }),
        ];
    }
}
