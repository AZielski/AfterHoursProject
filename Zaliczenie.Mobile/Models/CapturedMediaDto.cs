using Zaliczenie.Mobile.Models.Enums;

namespace Zaliczenie.Mobile.Models;

public sealed record CapturedMedia(
    string FilePath,
    MediaKind Kind,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTime CapturedAtUtc,
    TimeSpan? Duration
);
