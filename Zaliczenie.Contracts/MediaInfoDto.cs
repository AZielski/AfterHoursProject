namespace Zaliczenie.Contracts;

public sealed record MediaInfoDto(
    long Id,
    string MediaType,
    string MimeType,
    long SizeBytes,
    double? DurationSeconds
);
