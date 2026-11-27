namespace Zaliczenie.Contracts;

public static class ThreatScale
{
    public const int Min = 0;
    public const int Max = 4;
    public const int AlertThreshold = 3;

    public static IReadOnlyList<ThreatLevelInfo> Levels { get; } =
    [
        new(0, "Brak zagrożenia", "Ptak, samolot, balon lub fałszywy alarm."),
        new(1, "Niskie", "Dron rekreacyjny w otwartym terenie, bez oznak naruszeń."),
        new(2, "Umiarkowane", "Dron nad zabudową lub ludźmi, możliwe naruszenie przepisów."),
        new(
            3,
            "Wysokie",
            "Dron nad infrastrukturą krytyczną lub zgromadzeniem, lot nocny, wielu świadków."
        ),
        new(4, "Krytyczne", "Widoczny ładunek, zrzut, rój dronów lub oznaki wrogich zamiarów."),
    ];

    public static string Name(int level) =>
        Levels.FirstOrDefault(l => l.Level == level)?.Name ?? $"Poziom {level}";

    public static string Description(int level) =>
        Levels.FirstOrDefault(l => l.Level == level)?.Description ?? "";
}
