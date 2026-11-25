using Zaliczenie.ApiService.Threats.Interfaces;

namespace Zaliczenie.ApiService.Threats;

public sealed class HeuristicThreatClassifier : IThreatClassifier
{
    private static readonly string[] Benign =
    [
        "ptak",
        "samolot",
        "helikopter",
        "balon",
        "latawiec",
        "gwiazda",
        "satelita",
    ];
    private static readonly string[] Critical =
    [
        "ładunek",
        "paczka",
        "zrzut",
        "zrzuca",
        "broń",
        "rój",
        "kilka dronów",
        "wybuch",
        "dym",
    ];
    private static readonly string[] Sensitive =
    [
        "lotnisko",
        "szkoła",
        "szkołą",
        "szpital",
        "elektrownia",
        "wojsk",
        "koszary",
        "więzienie",
        "stadion",
        "zgromadzenie",
        "demonstracja",
        "rafineria",
        "port",
        "most",
    ];
    private static readonly string[] DroneWords =
    [
        "dron",
        "quadrocopter",
        "śmigła",
        "brzęczy",
        "bzyczy",
        "wiruje",
    ];

    private static readonly TimeZoneInfo PolandTime = TimeZoneInfo.FindSystemTimeZoneById(
        "Europe/Warsaw"
    );

    public Task<ThreatSuggestion> ClassifyAsync(
        ThreatInput input,
        CancellationToken cancellationToken
    )
    {
        var text = input.Description?.ToLowerInvariant() ?? "";
        var reasons = new List<string>();
        var level = 1;
        var confidence = 0.5;
        var objectType = "unknown";

        if (Matches(text, Benign, out var benignWord) && !Matches(text, DroneWords, out _))
        {
            reasons.Add($"Opis wskazuje na obiekt niebędący dronem („{benignWord}”).");
            return Task.FromResult(Suggest(0, 0.6, "not_drone", reasons));
        }

        if (Matches(text, DroneWords, out var droneWord))
        {
            reasons.Add($"Opis wskazuje na drona („{droneWord}”).");
            objectType = "multirotor";
            confidence += 0.1;
        }

        if (Matches(text, Critical, out var criticalWord))
        {
            reasons.Add($"Możliwy ładunek lub wrogie działanie („{criticalWord}”).");
            level += 3;
            confidence += 0.1;
        }

        if (Matches(text, Sensitive, out var sensitiveWord))
        {
            reasons.Add($"Lot w pobliżu obiektu wrażliwego („{sensitiveWord}”).");
            level += 2;
        }

        var localHour = TimeZoneInfo.ConvertTimeFromUtc(input.ReportedAtUtc, PolandTime).Hour;

        if (localHour is >= 22 or < 5)
        {
            reasons.Add("Lot nocny.");
            level += 1;
        }

        if (input.IndependentWitnessesNearby >= 1)
        {
            reasons.Add(
                $"Niezależne zgłoszenia w promieniu ok. 1 km w ciągu 30 min: {input.IndependentWitnessesNearby}."
            );
            level += 1;
            confidence += 0.15;
        }

        if (input.HasVideo)
        {
            confidence += 0.05;
        }

        if (input.LocationFromMockProvider)
        {
            reasons.Add("Uwaga: lokalizacja z aplikacji symulującej GPS.");
            confidence -= 0.25;
        }

        if (reasons.Count == 0)
        {
            reasons.Add("Brak dodatkowych informacji w opisie — ocena domyślna.");
        }

        return Task.FromResult(Suggest(level, confidence, objectType, reasons));
    }

    private static ThreatSuggestion Suggest(
        int level,
        double confidence,
        string objectType,
        List<string> reasons
    ) =>
        new(
            Math.Clamp(level, 0, 4),
            Math.Clamp(confidence, 0.2, 0.95),
            objectType,
            reasons,
            "heurystyka",
            "1.0"
        );

    private static bool Matches(string text, string[] words, out string? matched)
    {
        matched = words.FirstOrDefault(text.Contains);
        return matched is not null;
    }
}
