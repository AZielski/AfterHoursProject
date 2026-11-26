namespace Zaliczenie.Web.Others;

public static class StatusDisplay
{
    public static string Name(string status) =>
        status switch
        {
            "New" => "Nowe",
            "UnderReview" => "W analizie",
            "FieldVerification" => "Weryfikacja w terenie",
            "Confirmed" => "Potwierdzone",
            "Rejected" => "Odrzucone",
            "Closed" => "Zamknięte",
            _ => status,
        };

    public static string Color(string status) =>
        status switch
        {
            "New" => "#6B7280",
            "UnderReview" => "#2563EB",
            "FieldVerification" => "#D97706",
            "Confirmed" => "#DC2626",
            "Rejected" => "#4B5563",
            "Closed" => "#16A34A",
            _ => "#9CA3AF",
        };

    public static string ThreatColor(int? level) =>
        level switch
        {
            0 => "#16A34A",
            1 => "#CA8A04",
            2 => "#EA580C",
            3 => "#DC2626",
            4 => "#7F1D1D",
            _ => "#9CA3AF",
        };

    public static string ObjectTypeName(string? type) =>
        type switch
        {
            "multirotor" => "dron wielowirnikowy",
            "bird" => "ptak",
            "not_drone" => "obiekt niebędący dronem",
            _ => "nieznany",
        };
}
