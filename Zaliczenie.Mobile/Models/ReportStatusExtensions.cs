using Zaliczenie.Mobile.Models.Enums;

namespace Zaliczenie.Mobile.Models;

public static class ReportStatusExtensions
{
    public static string ToPolish(this ReportStatus status) =>
        status switch
        {
            ReportStatus.New => "Nowe",
            ReportStatus.UnderReview => "W analizie",
            ReportStatus.FieldVerification => "Weryfikacja w terenie",
            ReportStatus.Confirmed => "Potwierdzone",
            ReportStatus.Rejected => "Odrzucone",
            ReportStatus.Closed => "Zamknięte",
            _ => status.ToString(),
        };

    public static Color ToColor(this ReportStatus status) =>
        status switch
        {
            ReportStatus.New => Color.FromArgb("#6B7280"),
            ReportStatus.UnderReview => Color.FromArgb("#2563EB"),
            ReportStatus.FieldVerification => Color.FromArgb("#D97706"),
            ReportStatus.Confirmed => Color.FromArgb("#DC2626"),
            ReportStatus.Rejected => Color.FromArgb("#4B5563"),
            ReportStatus.Closed => Color.FromArgb("#16A34A"),
            _ => Colors.Gray,
        };

    public static ReportStatus Parse(string? value)
    {
        return Enum.TryParse<ReportStatus>(value, ignoreCase: true, out var status)
            ? status
            : ReportStatus.New;
    }
}
