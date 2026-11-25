namespace Zaliczenie.Web;

public static class DeviceDisplay
{
    public static string TypeName(string type) =>
        type switch
        {
            "CameraVisible" => "Kamera (światło widzialne)",
            "CameraInfrared" => "Kamera termowizyjna (IR)",
            "DirectionalMicrophone" => "Mikrofon kierunkowy",
            "Radar" => "Radar",
            _ => type,
        };

    public static string StatusName(string status) =>
        status switch
        {
            "Online" => "Działa",
            "Degraded" => "Zakłócenia",
            "Fault" => "Awaria",
            "NoPower" => "Brak zasilania",
            "Offline" => "Brak łączności",
            "Maintenance" => "Serwis",
            _ => status,
        };

    public static string StatusColor(string status) =>
        status switch
        {
            "Online" => "#16A34A",
            "Degraded" => "#CA8A04",
            "Fault" => "#DC2626",
            "NoPower" => "#7F1D1D",
            "Offline" => "#6B7280",
            _ => "#9CA3AF",
        };

    public static string HealthName(string status) =>
        status switch
        {
            "Ok" => "OK",
            "NoResponse" => "Brak odpowiedzi",
            _ => StatusName(status),
        };

    public static string HealthColor(string status) =>
        status switch
        {
            "Ok" => "#16A34A",
            "NoResponse" => "#6B7280",
            _ => StatusColor(status),
        };
}
