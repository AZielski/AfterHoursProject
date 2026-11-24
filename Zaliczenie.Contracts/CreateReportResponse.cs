namespace Zaliczenie.Contracts;

public sealed record CreateReportResponse(
    long Id,
    string Status,
    DateTime ReceivedAtUtc,
    bool AlreadyExisted
);
