using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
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

        app.MapGet("/reports/mine", GetMineAsync)
            .RequireAuthorization(AuthPolicies.Resident)
            .AddEndpointFilter<ActiveUserFilter>();

        app.MapGet("/reports/{id:long}", GetDetailsAsync)
            .RequireAuthorization(AuthPolicies.Resident)
            .AddEndpointFilter<ActiveUserFilter>();

        // Zdjęcie/nagranie: właściciel ALBO służby — sprawdzane w kodzie, nie w polityce
        app.MapGet("/reports/{id:long}/media/{mediaId:long}", GetMediaAsync)
            .RequireAuthorization()
            .AddEndpointFilter<ActiveUserFilter>();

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

    private static ProblemHttpResult Rejected(
        string detail,
        int statusCode = StatusCodes.Status400BadRequest
    )
    {
        return TypedResults.Problem(
            title: "Nie przyjęto zgłoszenia",
            detail: detail,
            statusCode: statusCode
        );
    }

    private static async Task<IResult> GetMineAsync(
        CurrentUserService currentUser,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        var reports = await db
            .Reports.Where(r => r.ReporterId == me.Id)
            .OrderByDescending(r => r.ReportedAt)
            .Take(100)
            .Select(r => new ReportSummaryDto(
                r.Id,
                r.ReportedAt,
                r.Status.ToString(),
                r.Latitude,
                r.Longitude,
                r.Description
            ))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(reports);
    }

    private static async Task<IResult> GetDetailsAsync(
        long id,
        CurrentUserService currentUser,
        AppDbContext db,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        var report = await db
            .Reports.Where(r => r.Id == id && r.ReporterId == me.Id)
            .Select(r => new ReportDetailsDto(
                r.Id,
                r.ReportedAt,
                r.ReceivedAt,
                r.Status.ToString(),
                r.Latitude,
                r.Longitude,
                (double?)r.GpsAccuracyM,
                r.Description,
                r.StatusHistory.OrderByDescending(h => h.ChangedAt)
                    .Select(h => new StatusHistoryEntryDto(
                        h.NewStatus.ToString(),
                        h.ChangedAt,
                        h.Comment
                    ))
                    .ToList(),
                r.MediaFiles.OrderBy(m => m.Id)
                    .Select(m => new MediaInfoDto(
                        m.Id,
                        m.MediaType.ToString(),
                        m.MimeType,
                        m.SizeBytes,
                        (double?)m.DurationS
                    ))
                    .ToList()
            ))
            .SingleOrDefaultAsync(cancellationToken);

        return report is null ? Results.NotFound() : Results.Ok(report);
    }

    private static async Task<IResult> GetMediaAsync(
        long id,
        long mediaId,
        CurrentUserService currentUser,
        AppDbContext db,
        IMediaStorage storage,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        var isStaff =
            currentUser.IsInRole(AuthRoles.Operator)
            || currentUser.IsInRole(AuthRoles.Officer)
            || currentUser.IsInRole(AuthRoles.Admin);

        var media = await db
            .MediaFiles.Where(m =>
                m.Id == mediaId && m.ReportId == id && (isStaff || m.Report!.ReporterId == me.Id)
            )
            .Select(m => new { m.StorageUri, m.MimeType })
            .SingleOrDefaultAsync(cancellationToken);

        if (media is null)
            return Results.NotFound();

        var stream = await storage.OpenReadAsync(media.StorageUri, cancellationToken);
        return TypedResults.Stream(stream, media.MimeType, enableRangeProcessing: true);
    }
}
