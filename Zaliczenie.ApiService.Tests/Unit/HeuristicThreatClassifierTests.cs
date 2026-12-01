using Zaliczenie.ApiService.Threats;
using Zaliczenie.ApiService.Threats.Data;

namespace Zaliczenie.ApiService.Tests.Unit;

public class HeuristicThreatClassifierTests
{
    // 12:00 UTC in January = 13:00 in Warsaw (day); 23:00 UTC = 00:00 in Warsaw (night).
    private static readonly DateTime Day = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Night = new(2026, 1, 15, 23, 0, 0, DateTimeKind.Utc);

    private readonly HeuristicThreatClassifier classifier = new();

    private static ThreatInput Report(
        string? description,
        DateTime? at = null,
        bool hasVideo = false,
        bool mock = false,
        int witnesses = 0,
        bool sensors = false
    ) => new(description, at ?? Day, hasVideo, mock, witnesses, sensors);

    private static TrackThreatInput Track(
        DateTime? firstSeen = null,
        double speed = 10,
        double altitude = 200,
        double distance = 1000,
        int stations = 1,
        int acoustic = 0,
        int visual = 0,
        int thermal = 0,
        int bird = 0
    ) =>
        new(
            firstSeen ?? Day,
            speed,
            altitude,
            distance,
            stations,
            acoustic,
            visual,
            thermal,
            bird
        );

    // ---------- Reports ----------

    [Fact]
    public async Task Report_NoInformation_DefaultLevelOneWithDefaultReason()
    {
        var result = await classifier.ClassifyAsync(Report(null), default);

        Assert.Equal(1, result.Level);
        Assert.Equal(0.5, result.Confidence, 3);
        Assert.Equal("unknown", result.ObjectType);
        Assert.Equal("heurystyka", result.ModelName);
        Assert.Equal("1.0", result.ModelVersion);
        Assert.Contains("ocena domyślna", Assert.Single(result.Reasons));
    }

    [Theory]
    [InlineData("Widziałem ptaka nad domem")]
    [InlineData("To chyba SAMOLOT")]
    public async Task Report_BenignObject_WithoutDroneWords_IsNotDrone(string description)
    {
        var result = await classifier.ClassifyAsync(Report(description, at: Night), default);

        Assert.Equal(0, result.Level);
        Assert.Equal("not_drone", result.ObjectType);
        Assert.Equal(0.6, result.Confidence, 3);
    }

    [Fact]
    public async Task Report_BenignWordButAlsoDrone_IsTreatedAsDrone()
    {
        var result = await classifier.ClassifyAsync(
            Report("Dron leciał obok ptaka"),
            default
        );

        Assert.Equal("multirotor", result.ObjectType);
        Assert.Equal(1, result.Level);
        Assert.Equal(0.6, result.Confidence, 3);
    }

    [Fact]
    public async Task Report_CriticalAndSensitive_IsClampedToFour()
    {
        var result = await classifier.ClassifyAsync(
            Report("Dron zrzuca paczkę nad szkołą"),
            default
        );

        Assert.Equal(4, result.Level);
        Assert.Contains(result.Reasons, r => r.Contains("ładunek"));
        Assert.Contains(result.Reasons, r => r.Contains("obiektu wrażliwego"));
    }

    [Fact]
    public async Task Report_SensitivePlaceOnly_AddsTwoLevels()
    {
        var result = await classifier.ClassifyAsync(Report("Coś lata przy szpitalu"), default);

        Assert.Equal(3, result.Level);
    }

    [Fact]
    public async Task Report_AtNight_AddsLevelAndReason()
    {
        var result = await classifier.ClassifyAsync(Report(null, at: Night), default);

        Assert.Equal(2, result.Level);
        Assert.Equal("Lot nocny.", Assert.Single(result.Reasons));
    }

    [Fact]
    public async Task Report_WitnessesSensorsAndVideo_RaiseLevelAndConfidence()
    {
        var result = await classifier.ClassifyAsync(
            Report("dron", hasVideo: true, witnesses: 2, sensors: true),
            default
        );

        // 1 + witnesses + sensors
        Assert.Equal(3, result.Level);
        // 0.5 + 0.1 (drone) + 0.15 (witnesses) + 0.2 (sensors) + 0.05 (video), max 0.95
        Assert.Equal(0.95, result.Confidence, 3);
        Assert.Contains(result.Reasons, r => r.Contains("Niezależne zgłoszenia") && r.Contains("2"));
        Assert.Contains(result.Reasons, r => r.Contains("radar"));
    }

    [Fact]
    public async Task Report_MockLocation_LowersConfidenceAndWarns()
    {
        var result = await classifier.ClassifyAsync(Report(null, mock: true), default);

        Assert.Equal(0.25, result.Confidence, 3);
        Assert.Contains("symulującej GPS", Assert.Single(result.Reasons));
    }

    // ---------- Tracks ----------

    [Fact]
    public async Task Track_OnlyBirdIndications_IsBird()
    {
        var result = await classifier.ClassifyTrackAsync(Track(bird: 2), default);

        Assert.Equal(0, result.Level);
        Assert.Equal("bird", result.ObjectType);
        Assert.Equal(0.7, result.Confidence, 3);
    }

    [Fact]
    public async Task Track_ManyBirdIndications_ConfidenceIsCapped()
    {
        var result = await classifier.ClassifyTrackAsync(Track(bird: 20), default);

        Assert.Equal(0.9, result.Confidence, 3);
    }

    [Fact]
    public async Task Track_RadarOnly_LevelOneWithNoConfirmationReason()
    {
        var result = await classifier.ClassifyTrackAsync(Track(), default);

        Assert.Equal(1, result.Level);
        Assert.Equal("unknown", result.ObjectType);
        Assert.Equal(0.45, result.Confidence, 3);
        Assert.Contains("Brak potwierdzenia", Assert.Single(result.Reasons));
    }

    [Fact]
    public async Task Track_AllDroneSensors_IsMultirotorWithHigherConfidence()
    {
        var result = await classifier.ClassifyTrackAsync(
            Track(acoustic: 1, visual: 2, thermal: 3, bird: 1, stations: 2),
            default
        );

        Assert.Equal("multirotor", result.ObjectType);
        Assert.Equal(2, result.Level);
        // 0.45 + 0.2 + 0.15 + 0.1 + 0.1 (two stations), max 0.95
        Assert.Equal(0.95, result.Confidence, 3);
        Assert.Contains(result.Reasons, r => r.Contains("akustyczna"));
        Assert.Contains(result.Reasons, r => r.Contains("wizualne"));
        Assert.Contains(result.Reasons, r => r.Contains("cieplna"));
        Assert.Contains(result.Reasons, r => r.Contains("2 stacje"));
    }

    [Fact]
    public async Task Track_ThermalOnly_KeepsUnknownTypeButCountsAsEvidence()
    {
        var result = await classifier.ClassifyTrackAsync(Track(thermal: 1), default);

        Assert.Equal("unknown", result.ObjectType);
        Assert.Equal(2, result.Level);
    }

    [Fact]
    public async Task Track_LowAndCloseFastAtNight_IsClampedToFour()
    {
        var result = await classifier.ClassifyTrackAsync(
            Track(firstSeen: Night, speed: 25, altitude: 100, distance: 150, acoustic: 1),
            default
        );

        Assert.Equal(4, result.Level);
        Assert.Contains(result.Reasons, r => r.Contains("od stacji bazowej"));
        Assert.Contains(result.Reasons, r => r.Contains("Wysoka prędkość"));
        Assert.Contains("Lot nocny.", result.Reasons);
    }

    [Theory]
    [InlineData(100, 200)] // close, but high enough
    [InlineData(400, 100)] // low, but far enough
    public async Task Track_NotBothCloseAndLow_NoInfrastructureReason(
        double distance,
        double altitude
    )
    {
        var result = await classifier.ClassifyTrackAsync(
            Track(distance: distance, altitude: altitude),
            default
        );

        Assert.DoesNotContain(result.Reasons, r => r.Contains("od stacji bazowej"));
    }
}
