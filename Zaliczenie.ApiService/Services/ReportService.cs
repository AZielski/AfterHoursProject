using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Dto;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Hubs.Interfaces;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Services;

public class ReportService(
    [FromServices] IReportRepository reportRepository,
    [FromServices] IMediaStorage storage,
    [FromServices] IMediaRepository mediaRepository,
    [FromServices] IAuditLogRepository auditLogRepository,
    [FromServices] IClassificationRepository classificationRepository,
    [FromServices] IClassificationQueue classificationQueue,
    [FromServices] IHubContext<ReportsHub, IReportsHubClient> hubContext,
    [FromServices] IReportStatusHistoryRepository reportStatusHistoryRepository,
    [FromServices] ILogger<ReportService> logger
) : IReportService
{
    private static readonly Dictionary<string, (MediaKind Kind, string Extension)> AllowedTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = (MediaKind.Photo, ".jpg"),
            ["image/png"] = (MediaKind.Photo, ".png"),
            ["video/mp4"] = (MediaKind.Video, ".mp4"),
            ["video/3gpp"] = (MediaKind.Video, ".3gp"),
            ["video/quicktime"] = (MediaKind.Video, ".mov"),
        };

    public async Task<IEnumerable<ReportSummaryDto>> GetMine(
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        IEnumerable<ReportSummaryDto> reports = await reportRepository.GetMine(
            me.Id,
            cancellationToken
        );
        return reports;
    }

    public async Task<ReportDetailsDto?> GetDetails(
        long id,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        var report = await reportRepository.GetDetails(id, me.Id, cancellationToken);
        return report;
    }

    public async Task<(Stream stream, string mimeType)?> GetMedia(
        long id,
        long mediaId,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        var isStaff =
            currentUser.IsInRole(AuthRoles.Operator)
            || currentUser.IsInRole(AuthRoles.Officer)
            || currentUser.IsInRole(AuthRoles.Admin);

        var media = await mediaRepository.GetMediaById(
            id,
            mediaId,
            isStaff,
            me.Id,
            cancellationToken
        );

        if (media is null)
        {
            return null;
        }

        var stream = await storage.OpenReadAsync(media.StorageUri, cancellationToken);

        if (isStaff)
        {
            await auditLogRepository.AddAuditLog(mediaId, id, me.Id, cancellationToken);
        }

        return new(stream, media.MimeType);
    }

    public async Task<IEnumerable<PanelReportDto>> GetPanelReport(
        int take,
        CancellationToken cancellationToken
    )
    {
        IEnumerable<Report> reports = await reportRepository.GetForPanel(take);
        IEnumerable<Classification> classifications = await classificationRepository.GetForReportId(
            [.. reports.Select(r => r.Id)],
            cancellationToken
        );

        var rows = reports
            .Select(report => new
            {
                report.Id,
                report.ReportedAt,
                report.ReceivedAt,
                report.Status,
                report.Latitude,
                report.Longitude,
                report.GpsAccuracyM,
                report.Description,
                ReporterName = report.Reporter.DisplayName,
                Media = report
                    .MediaFiles.OrderBy(m => m.Id)
                    .Select(media => new
                    {
                        media.Id,
                        media.MediaType,
                        media.MimeType,
                        media.SizeBytes,
                        media.DurationS,
                    })
                    .ToList(),
                Threat = classifications.FirstOrDefault(classification =>
                    classification.ReportId == report.Id
                ),
            })
            .ToList();

        return
        [
            .. rows.Select(row => new PanelReportDto(
                row.Id,
                row.ReportedAt,
                row.ReceivedAt,
                row.Status.ToString(),
                row.Latitude,
                row.Longitude,
                row.GpsAccuracyM,
                row.Description,
                row.ReporterName,
                row.Media.Count,
                [
                    .. ReportStatusTransitions
                        .AllowedFrom(row.Status)
                        .Select(status => status.ToString()),
                ],
                [
                    .. row.Media.Select(media => new MediaInfoDto(
                        media.Id,
                        media.MediaType.ToString(),
                        media.MimeType,
                        media.SizeBytes,
                        media.DurationS
                    )),
                ],
                row.Threat?.ThreatLevel,
                row.Threat?.Source.ToString()
            )),
        ];
    }

    public async Task<(
        CreateReportResponse? data,
        ReportServiceResultStatus reason
    )> TryCreateReport(
        string metadata,
        IFormFile file,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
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
            return new(null, ReportServiceResultStatus.IncorrectMetadataFormat);
        }

        if (meta is null)
        {
            return new(null, ReportServiceResultStatus.NoMetadata);
        }

        var errors = Validate(meta);

        if (errors.Count > 0)
        {
            return new(null, ReportServiceResultStatus.IncorrectMetadataFormat);
        }

        if (file.Length == 0)
        {
            return new(null, ReportServiceResultStatus.FileIsEmpty);
        }

        if (!AllowedTypes.TryGetValue(file.ContentType, out var type))
        {
            return new(null, ReportServiceResultStatus.UnhandledFileFormat);
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);

        var existing = await reportRepository.GetDuplicate(
            me.Id,
            meta.ClientReportId,
            cancellationToken
        );

        if (existing is not null)
        {
            logger.LogInformation(
                "Zgłoszenie {ClientReportId} już istnieje (id {Id}) — ponowienie",
                meta.ClientReportId,
                existing.Id
            );

            return new(
                new CreateReportResponse(
                    existing.Id,
                    existing.Status.ToString(),
                    existing.ReceivedAt,
                    AlreadyExisted: true
                ),
                ReportServiceResultStatus.OK
            );
        }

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

            return new(null, ReportServiceResultStatus.ControlSumDoesNotMatch);
        }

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

        try
        {
            await reportRepository.Add(report);
        }
        catch
        {
            await storage.DeleteAsync(stored.StorageUri, CancellationToken.None);
            logger.LogCritical("Could not save new report.");
            throw;
        }

        logger.LogInformation(
            "Przyjęto zgłoszenie {Id} ({Kind}, {Size} B) od {User}",
            report.Id,
            type.Kind,
            stored.SizeBytes,
            me.Id
        );

        try
        {
            var panelDto = await GetPanelReport(1, cancellationToken);
            await hubContext.Clients.All.ReportCreated(panelDto.Single());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się powiadomić panelu o zgłoszeniu {Id}", report.Id);
        }

        await classificationQueue.EnqueueAsync(report.Id, CancellationToken.None);

        return (
            new CreateReportResponse(
                report.Id,
                report.Status.ToString(),
                report.ReceivedAt,
                AlreadyExisted: false
            ),
            ReportServiceResultStatus.OK
        );
    }

    public async Task<ReportServiceResultStatus> ChangeStatus(
        long id,
        ChangeReportStatusRequest request,
        CurrentUserService currentUser,
        CancellationToken cancellationToken
    )
    {
        if (
            !Enum.TryParse<ReportStatus>(request.NewStatus, out var newStatus)
            || !Enum.TryParse<ReportStatus>(request.ExpectedStatus, out var expectedStatus)
        )
            return ReportServiceResultStatus.UknownStatus;

        var report = await reportRepository.GetById(id, cancellationToken);

        if (report is null)
        {
            return ReportServiceResultStatus.NotFound;
        }

        if (report.Status != expectedStatus)
        {
            return ReportServiceResultStatus.ChangedInMeantime;
        }

        if (!ReportStatusTransitions.CanTransition(report.Status, newStatus))
        {
            return ReportServiceResultStatus.CannotTransition;
        }

        if (
            ReportStatusTransitions.RequiresComment(newStatus)
            && string.IsNullOrWhiteSpace(request.Comment)
        )
        {
            return ReportServiceResultStatus.RequiredDescription;
        }

        var me = await currentUser.GetOrCreateAsync(cancellationToken);
        var oldStatus = report.Status;
        var comment = request.Comment?.Trim();

        report.Status = newStatus;

        var status = new ReportStatusHistory
        {
            ReportId = report.Id,
            OldStatus = oldStatus,
            NewStatus = newStatus,
            ChangedById = me.Id,
            Comment = comment,
        };

        await reportStatusHistoryRepository.Add(status, cancellationToken);

        await auditLogRepository.AddAuditLog(
            new AuditLog
            {
                UserId = me.Id,
                Action = "change_report_status",
                EntityType = "report",
                EntityId = report.Id.ToString(),
                Details = JsonSerializer.Serialize(
                    new
                    {
                        from = oldStatus.ToString(),
                        to = newStatus.ToString(),
                        comment,
                    }
                ),
            },
            cancellationToken
        );

        try
        {
            await hubContext.Clients.All.ReportStatusChanged(
                new ReportStatusChangedEvent(
                    report.Id,
                    newStatus.ToString(),
                    [.. ReportStatusTransitions.AllowedFrom(newStatus).Select(s => s.ToString())],
                    me.DisplayName,
                    comment
                )
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się powiadomić panelu o zmianie {Id}", report.Id);
        }

        logger.LogInformation(
            "Zgłoszenie {Id}: {From} → {To} (operator {User})",
            report.Id,
            oldStatus,
            newStatus,
            me.Id
        );

        return ReportServiceResultStatus.OK;
    }

    private static Dictionary<string, string[]> Validate(CreateReportMetadata m)
    {
        var errors = new Dictionary<string, string[]>();

        if (m.ClientReportId == Guid.Empty)
        {
            errors["clientReportId"] = ["Brak identyfikatora zgłoszenia."];
        }

        if (m.Latitude is < -90 or > 90 || m.Longitude is < -180 or > 180)
        {
            errors["location"] = ["Współrzędne poza zakresem."];
        }

        if (m.CapturedAtUtc.Kind != DateTimeKind.Utc)
        {
            errors["capturedAtUtc"] = ["Czas musi być podany w UTC."];
        }
        else if (m.CapturedAtUtc > DateTime.UtcNow.AddMinutes(5))
        {
            errors["capturedAtUtc"] =
            [
                "Czas zgłoszenia jest w przyszłości — sprawdź zegar telefonu.",
            ];
        }
        else if (m.CapturedAtUtc < DateTime.UtcNow.AddDays(-1))
        {
            errors["capturedAtUtc"] = ["Zgłoszenie jest starsze niż 24 godziny."];
        }

        if (m.Description is { Length: > 500 })
        {
            errors["description"] = ["Opis może mieć maksymalnie 500 znaków."];
        }

        if (m.MediaSha256 is not { Length: 64 } || !m.MediaSha256.All(Uri.IsHexDigit))
        {
            errors["mediaSha256"] = ["Nieprawidłowa suma kontrolna."];
        }

        return errors;
    }
}
