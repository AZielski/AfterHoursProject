using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.Models.Enums;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.Services;

public class MediaCaptureService(IMediaPicker mediaPicker, ILogger<MediaCaptureService> logger)
    : IMediaCaptureService
{
    private const long MaxVideoBytes = 30 * 1024 * 1024; // 30MB
    private static readonly TimeSpan MaxVideoDuration = TimeSpan.FromSeconds(20);

    private static string PendingDirectory => Path.Combine(FileSystem.AppDataDirectory, "pending");

    public Task<CapturedMedia?> CapturePhotoAsync()
    {
        return CaptureAsync(MediaKind.Photo);
    }

    public Task<CapturedMedia?> CaptureVideoAsync()
    {
        return CaptureAsync(MediaKind.Video);
    }

    private async Task<CapturedMedia?> CaptureAsync(MediaKind kind)
    {
        if (!mediaPicker.IsCaptureSupported)
        {
            throw new MediaCaptureException("Na tym urządzeniu nie znaleziono aparatu.");
        }

        FileResult? result;

        try
        {
#if ANDROID
            // Android może zabić proces aplikacji, gdy aparat jest na pierwszym planie.
            // MAUI zapamiętuje wtedy niedokończoną operację i blokuje kolejne,
            // więc najpierw odzyskujemy jej wynik albo ją odrzucamy.
            result = await RecoverPendingCaptureAsync(kind);
            if (result is not null)
            {
                return await SaveAsync(result, kind);
            }

            try
            {
                result = await LaunchCaptureAsync(kind);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Aparat: odrzucam zawieszoną operację MediaPicker");
                await MediaPicker.DiscardPendingMediaPickerOperationAsync();
                result = await LaunchCaptureAsync(kind);
            }
#else
            result = await LaunchCaptureAsync(kind);
#endif
        }
        catch (PermissionException)
        {
            throw new MediaCaptureException(
                "Aplikacja nie ma dostępu do aparatu. Nadaj uprawnienie w ustawieniach aplikacji.",
                canOpenSettings: true
            );
        }
        catch (FeatureNotSupportedException)
        {
            throw new MediaCaptureException(
                "Na tym urządzeniu nie można zrobić zdjęcia ani nagrania."
            );
        }

        if (result is null)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Aparat: użytkownik anulował ({Kind})", kind);
            }
            return null;
        }

        return await SaveAsync(result, kind);
    }

    private Task<FileResult?> LaunchCaptureAsync(MediaKind kind)
    {
        return kind == MediaKind.Photo
            ? mediaPicker.CapturePhotoAsync(
                new MediaPickerOptions
                {
                    Title = "Zdjęcie nieba",
                    MaximumWidth = 1920,
                    MaximumHeight = 1920,
                    CompressionQuality = 85,
                    RotateImage = true,
                }
            )
            : mediaPicker.CaptureVideoAsync(new MediaPickerOptions { Title = "Nagranie nieba" });
    }

#if ANDROID
    private async Task<FileResult?> RecoverPendingCaptureAsync(MediaKind kind)
    {
        var wanted =
            kind == MediaKind.Photo
                ? RecoveredMediaPickerResultKind.CapturePhoto
                : RecoveredMediaPickerResultKind.CaptureVideo;

        FileResult? recovered = null;

        foreach (var item in await MediaPicker.GetRecoveredMediaPickerResultsAsync())
        {
            if (recovered is null && item.Kind == wanted && item.Files.Count > 0)
            {
                recovered = item.Files[0];

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Aparat: odzyskano wynik po restarcie aplikacji ({Kind})",
                        kind
                    );
                }
            }

            await MediaPicker.ClearRecoveredMediaPickerResultAsync(item.Id);
        }

        return recovered;
    }
#endif

    private async Task<CapturedMedia> SaveAsync(FileResult result, MediaKind kind)
    {
        var capturedAtUtc = DateTime.UtcNow;

        Directory.CreateDirectory(PendingDirectory);
        var extension = kind == MediaKind.Photo ? ".jpg" : ExtensionOr(result.FileName, ".mp4");
        var targetPath = Path.Combine(PendingDirectory, $"{Guid.NewGuid():N}{extension}");

        await using (var source = await result.OpenReadAsync())
        await using (var target = File.Create(targetPath))
        {
            await source.CopyToAsync(target);
        }

        var sizeBytes = new FileInfo(targetPath).Length;
        var duration = kind == MediaKind.Video ? GetVideoDuration(targetPath) : null;

        if (kind == MediaKind.Video && (sizeBytes > MaxVideoBytes || duration > MaxVideoDuration))
        {
            File.Delete(targetPath);
            throw new MediaCaptureException(
                $"Nagranie jest za długie ({duration?.TotalSeconds:F0} s, {sizeBytes / 1024.0 / 1024.0:F1} MB). "
                    + $"Nagraj maksymalnie {MaxVideoDuration.TotalSeconds:F0} sekund."
            );
        }

        var sha256 = await ComputeSha256Async(targetPath);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Aparat: zapisano {Kind}, {Size} B, SHA-256 {Hash}",
                kind,
                sizeBytes,
                sha256
            );
        }

        return new CapturedMedia(
            targetPath,
            kind,
            result.ContentType ?? (kind == MediaKind.Photo ? "image/jpeg" : "video/mp4"),
            sizeBytes,
            sha256,
            capturedAtUtc,
            duration
        );
    }

    public void Delete(CapturedMedia media)
    {
        try
        {
            if (File.Exists(media.FilePath))
                File.Delete(media.FilePath);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Aparat: nie udało się usunąć {Path}", media.FilePath);
        }
    }

    private static async Task<string> ComputeSha256Async(string path)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream);
        return Convert.ToHexStringLower(hash);
    }

    private static TimeSpan? GetVideoDuration(string path)
    {
#if ANDROID
        using var retriever = new Android.Media.MediaMetadataRetriever();
        retriever.SetDataSource(path);
        var milliseconds = retriever.ExtractMetadata(Android.Media.MetadataKey.Duration);
        return long.TryParse(milliseconds, out var ms) ? TimeSpan.FromMilliseconds(ms) : null;
#else
        return null;
#endif
    }

    private static string ExtensionOr(string? fileName, string fallback)
    {
        return Path.GetExtension(fileName) is { Length: > 0 } ext ? ext : fallback;
    }
}
