using Microsoft.Extensions.Options;
using Zaliczenie.BaseStation.Drivers.Data;
using Zaliczenie.BaseStation.Drivers.Interfaces;
using Zaliczenie.BaseStation.Simulation;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class DriverRegistry(
    IOptions<StationOptions> options,
    FaultSimulator faults,
    FlightScenario scenario
)
{
    public IReadOnlyList<ISensorDriver> CreateDrivers()
    {
        var code = options.Value.Code;
        var context = new SensorContext(options.Value, scenario);
        return
        [
            new VisibleCameraDriver($"{code}-VIS-01", faults, context),
            new InfraredCameraDriver($"{code}-IR-01", faults, context),
            new DirectionalMicrophoneDriver($"{code}-MIC-01", faults, context),
            new RadarDriver($"{code}-RAD-01", faults, context),
        ];
    }
}
