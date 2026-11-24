namespace Zaliczenie.Contracts;

public sealed record StatusHistoryEntryDto(string Status, DateTime ChangedAtUtc, string? Comment);
