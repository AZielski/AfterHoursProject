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
}
