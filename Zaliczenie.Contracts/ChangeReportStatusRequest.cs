namespace Zaliczenie.Contracts;

public sealed record ChangeReportStatusRequest(
    string ExpectedStatus,
    string NewStatus,
    string? Comment
);
