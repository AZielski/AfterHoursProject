namespace Zaliczenie.Contracts;

public sealed record ReportStatusChangedEvent(
    long Id,
    string Status,
    IReadOnlyList<string> AllowedNextStatuses,
    string? ChangedBy,
    string? Comment
);
