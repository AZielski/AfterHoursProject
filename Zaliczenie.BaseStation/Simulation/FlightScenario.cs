using Microsoft.Extensions.Options;
using Zaliczenie.BaseStation.Simulation.Data;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation.Simulation;

public sealed class FlightScenario
{
    private readonly StationOptions station;
    private readonly ILogger<FlightScenario> logger;
    private readonly Lock gate = new();
    private readonly List<Flight> flights = [];
    private DateTime nextSpawnUtc;
    private int counter;

    public FlightScenario(IOptions<StationOptions> options, ILogger<FlightScenario> logger)
    {
        station = options.Value;
        this.logger = logger;
        nextSpawnUtc = DateTime.UtcNow.AddSeconds(station.FirstFlightDelaySeconds);
    }

    public IReadOnlyList<SimTarget> TargetsAt(DateTime utc)
    {
        lock (gate)
        {
            if (utc >= nextSpawnUtc)
            {
                Spawn(utc);
                nextSpawnUtc = utc.AddSeconds(station.FlightIntervalSeconds);
            }

            flights.RemoveAll(f => f.EndsAtUtc < utc);
            return flights.Select(f => f.PositionAt(utc)).ToList();
        }
    }

    private void Spawn(DateTime utc)
    {
        var isBird = Random.Shared.NextDouble() < 0.25;
        var approachFrom = Random.Shared.NextDouble() * 360;
        var (Lat, Lon) = GeoMath.Offset(station.Latitude, station.Longitude, approachFrom, 1800);

        var heading = (approachFrom + 180 + Random.Shared.Next(-25, 26) + 360) % 360;
        double speed = isBird ? Random.Shared.Next(6, 12) : Random.Shared.Next(8, 22);
        double altitude = isBird ? Random.Shared.Next(15, 60) : Random.Shared.Next(40, 150);
        var duration = TimeSpan.FromSeconds(3600 / speed);

        var id = $"{station.Code}-{(isBird ? "B" : "D")}{++counter}";
        flights.Add(
            new Flight(
                id,
                isBird ? "bird" : "drone",
                Lat,
                Lon,
                altitude,
                speed,
                heading,
                utc,
                utc + duration
            )
        );

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Scenariusz: {Kind} {Id} — kurs {Heading:F0}°, {Speed} m/s, {Altitude} m, ok. {Seconds:F0} s",
                isBird ? "ptak" : "dron",
                id,
                heading,
                speed,
                altitude,
                duration.TotalSeconds
            );
        }
    }

    private sealed record Flight(
        string Id,
        string Kind,
        double StartLat,
        double StartLon,
        double AltitudeM,
        double SpeedMps,
        double HeadingDeg,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc
    )
    {
        public SimTarget PositionAt(DateTime utc)
        {
            var seconds = (utc - StartsAtUtc).TotalSeconds;
            var (Lat, Lon) = GeoMath.Offset(StartLat, StartLon, HeadingDeg, SpeedMps * seconds);
            var altitude = AltitudeM + Math.Sin(seconds / 10) * 5;
            return new SimTarget(Id, Kind, Lat, Lon, altitude, SpeedMps, HeadingDeg);
        }
    }
}
