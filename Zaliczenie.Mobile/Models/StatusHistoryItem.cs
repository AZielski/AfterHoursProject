using Zaliczenie.Contracts;
using Zaliczenie.Mobile.Models.Enums;

namespace Zaliczenie.Mobile.Models;

public sealed class StatusHistoryItem
{
    public ReportStatus Status { get; init; }
    public DateTime ChangedAtUtc { get; init; }
    public string? Comment { get; init; }

    public string StatusText => Status.ToPolish();
    public Color StatusColor => Status.ToColor();
    public string ChangedAtText => ChangedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    public bool HasComment => !string.IsNullOrWhiteSpace(Comment);

    public static StatusHistoryItem FromDto(StatusHistoryEntryDto dto) =>
        new()
        {
            Status = ReportStatusExtensions.Parse(dto.Status),
            ChangedAtUtc = dto.ChangedAtUtc,
            Comment = dto.Comment,
        };
}
