using Microsoft.Extensions.Options;
using Zaliczenie.BaseStation.Drivers.Interfaces;

namespace Zaliczenie.BaseStation.Drivers;

public sealed class DriverRegistry(IOptions<StationOptions> options, FaultSimulator faults)
{
    public IReadOnlyList<ISensorDriver> CreateDrivers()
    {
        var code = options.Value.Code;
        return
        [
            new VisibleCameraDriver($"{code}-VIS-01", faults),
            new InfraredCameraDriver($"{code}-IR-01", faults),
            new DirectionalMicrophoneDriver($"{code}-MIC-01", faults),
            new RadarDriver($"{code}-RAD-01", faults),
        ];
    }
}
