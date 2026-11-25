using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Zaliczenie.BaseStation.Drivers;

public sealed record FaultState(string Status, string? ErrorCode, string? Details);

public sealed class FaultSimulator(IOptions<StationOptions> options, ILogger<FaultSimulator> logger)
{
    private readonly ConcurrentDictionary<string, (FaultState State, DateTime Until)> active =
        new();

    public bool IsPowerCut(string serial) =>
        active.TryGetValue(serial, out var fault)
        && fault.State.Status == "NoPower"
        && fault.Until > DateTime.UtcNow;

    public FaultState? RollSelfTest(string serial)
    {
        if (active.TryGetValue(serial, out var current) && current.Until > DateTime.UtcNow)
        {
            return current.State;
        }

        active.TryRemove(serial, out _);

        var p = options.Value.FaultProbability;
        var roll = Random.Shared.NextDouble();

        FaultState? fault =
            roll < p * 0.3
                ? new(
                    "NoPower",
                    "PWR_LOSS",
                    "Brak zasilania urządzenia; zasilanie awaryjne nie przejęło obciążenia."
                )
            : roll < p * 0.7 ? new("Fault", "SENSOR_ERR", "Autotest czujnika zakończony błędem.")
            : roll < p
                ? new("Degraded", "LINK_DEGRADED", "Wysoki poziom błędów transmisji z czujnika.")
            : null;

        if (fault is null)
        {
            return null;
        }

        var duration = TimeSpan.FromSeconds(Random.Shared.Next(45, 120));
        active[serial] = (fault, DateTime.UtcNow + duration);
        logger.LogWarning(
            "Symulacja: {Serial} → {Status} na {Seconds:F0} s",
            serial,
            fault.Status,
            duration.TotalSeconds
        );
        return fault;
    }
}
