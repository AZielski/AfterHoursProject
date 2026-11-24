using System;
using System.Collections.Generic;
using System.Text;

namespace Zaliczenie.Mobile.Models;

public sealed record LocationResultDto(
    double Latitude,
    double Longitude,
    double? AccuracyMeters,
    double? AltitudeMeters,
    DateTimeOffset TimestampUtc,
    bool IsFromMockProvider
);
