namespace Zaliczenie.Contracts;

public sealed record SetActiveRequest(bool IsActive, string? Reason);
