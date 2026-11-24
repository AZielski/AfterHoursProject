using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Endpoints;

public static class ReportEndpoint
{
    private const long MaxUploadBytes = 40L * 1024 * 1024;

    private static readonly Dictionary<string, (MediaKind Kind, string Extension)> AllowedTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = (MediaKind.Photo, ".jpg"),
            ["image/png"] = (MediaKind.Photo, ".png"),
            ["video/mp4"] = (MediaKind.Video, ".mp4"),
            ["video/3gpp"] = (MediaKind.Video, ".3gp"),
            ["video/quicktime"] = (MediaKind.Video, ".mov"),
        };

    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/reports", CreateReportAsync)
            .RequireAuthorization(AuthPolicies.Resident)
            .AddEndpointFilter<ActiveUserFilter>()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes));

        return app;
    }

    private static async Task<IResult> CreateReportAsync(
        [FromForm] string metadata,
        IFormFile file,
        CurrentUserService currentUser,
        AppDbContext db,
        IMediaStorage storage,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken
    )
    {
        var logger = loggerFactory.CreateLogger("Reports");

        // ---------- 1. Metadane ----------
        CreateReportMetadata? meta;
        try
        {
            meta = JsonSerializer.Deserialize<CreateReportMetadata>(
                metadata,
                JsonSerializerOptions.Web
            );
        }
        catch (JsonException)
        {
            return Rejected("Nieprawidłowy format metadanych.");
        }

        if (meta is null)
            return Rejected("Brak metadanych.");

        var errors = Validate(meta);
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors, title: "Nie przyjęto zgłoszenia");

        // ---------- 2. Plik ----------
        if (file.Length == 0)
            return Rejected("Plik jest pusty.");

        if (!AllowedTypes.TryGetValue(file.ContentType, out var type))
            return Rejected(
                $"Nieobsługiwany typ pliku: {file.ContentType}.",
                StatusCodes.Status415UnsupportedMediaType
            );

        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        // ---------- 3. Idempotencja: czy to ponowienie? ----------
        var existing = await db
            .Reports.Where(r => r.ReporterId == me.Id && r.ClientReportId == meta.ClientReportId)
            .Select(r => new
            {
                r.Id,
                r.Status,
                r.ReceivedAt,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            logger.LogInformation(
                "Zgłoszenie {ClientReportId} już istnieje (id {Id}) — ponowienie",
                meta.ClientReportId,
                existing.Id
            );
            return TypedResults.Ok(
                new CreateReportResponse(
                    existing.Id,
                    existing.Status.ToString(),
                    existing.ReceivedAt,
                    AlreadyExisted: true
                )
            );
        }

        // ---------- 4. Zapis pliku + weryfikacja SHA-256 ----------
        StoredMediaDto stored;
        await using (var stream = file.OpenReadStream())
        {
            stored = await storage.SaveAsync(stream, type.Extension, cancellationToken);
        }

        if (!string.Equals(stored.Sha256, meta.MediaSha256, StringComparison.OrdinalIgnoreCase))
        {
            await storage.DeleteAsync(stored.StorageUri, CancellationToken.None);
            logger.LogWarning(
                "Niezgodny SHA-256: telefon {Client}, serwer {Server}",
                meta.MediaSha256,
                stored.Sha256
            );
            return Rejected(
                "Suma kontrolna pliku się nie zgadza — plik uszkodził się w transmisji. Wyślij ponownie.",
                StatusCodes.Status422UnprocessableEntity
            );
        }

        // ---------- 5. Rekordy w bazie ----------
        var report = new Report
        {
            ReporterId = me.Id,
            ClientReportId = meta.ClientReportId,
            ReportedAt = meta.CapturedAtUtc,
            Latitude = meta.Latitude,
            Longitude = meta.Longitude,
            GpsAccuracyM = (float?)meta.GpsAccuracyMeters,
            Description = string.IsNullOrWhiteSpace(meta.Description)
                ? null
                : meta.Description.Trim(),
            Status = ReportStatus.New,
            DeviceInfo = JsonSerializer.Serialize(
                new
                {
                    meta.DeviceModel,
                    meta.AppVersion,
                    meta.LocationFromMockProvider,
                    meta.LocationTimestampUtc,
                    meta.AltitudeMeters,
                }
            ),
        };

        report.MediaFiles.Add(
            new MediaFile
            {
                MediaType = type.Kind,
                MimeType = file.ContentType,
                StorageUri = stored.StorageUri,
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                EncryptionKeyId = "local-dev-unencrypted",
                CapturedAt = meta.CapturedAtUtc,
                DurationS = (float?)meta.MediaDurationSeconds,
            }
        );

        report.StatusHistory.Add(
            new ReportStatusHistory
            {
                NewStatus = ReportStatus.New,
                Comment = "Zgłoszenie przyjęte z aplikacji mobilnej",
            }
        );

        db.Reports.Add(report);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Kompensacja: baza się nie udała → usuń plik, żeby nie został „sierotą”
            await storage.DeleteAsync(stored.StorageUri, CancellationToken.None);
            throw;
        }

        logger.LogInformation(
            "Przyjęto zgłoszenie {Id} ({Kind}, {Size} B) od {User}",
            report.Id,
            type.Kind,
            stored.SizeBytes,
            me.Id
        );

        return TypedResults.Created(
            $"/reports/{report.Id}",
            new CreateReportResponse(
                report.Id,
                report.Status.ToString(),
                report.ReceivedAt,
                AlreadyExisted: false
            )
        );
    }

    private static Dictionary<string, string[]> Validate(CreateReportMetadata m)
    {
        var errors = new Dictionary<string, string[]>();

        if (m.ClientReportId == Guid.Empty)
            errors["clientReportId"] = ["Brak identyfikatora zgłoszenia."];

        if (m.Latitude is < -90 or > 90 || m.Longitude is < -180 or > 180)
            errors["location"] = ["Współrzędne poza zakresem."];

        if (m.CapturedAtUtc.Kind != DateTimeKind.Utc)
            errors["capturedAtUtc"] = ["Czas musi być podany w UTC."];
        else if (m.CapturedAtUtc > DateTime.UtcNow.AddMinutes(5))
            errors["capturedAtUtc"] =
            [
                "Czas zgłoszenia jest w przyszłości — sprawdź zegar telefonu.",
            ];
        else if (m.CapturedAtUtc < DateTime.UtcNow.AddDays(-1))
            errors["capturedAtUtc"] = ["Zgłoszenie jest starsze niż 24 godziny."];

        if (m.Description is { Length: > 500 })
            errors["description"] = ["Opis może mieć maksymalnie 500 znaków."];

        if (m.MediaSha256 is not { Length: 64 } || !m.MediaSha256.All(Uri.IsHexDigit))
            errors["mediaSha256"] = ["Nieprawidłowa suma kontrolna."];

        return errors;
    }

    private static IResult Rejected(
        string detail,
        int statusCode = StatusCodes.Status400BadRequest
    ) =>
        TypedResults.Problem(
            title: "Nie przyjęto zgłoszenia",
            detail: detail,
            statusCode: statusCode
        );
}
