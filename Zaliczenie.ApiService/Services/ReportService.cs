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
        return [.. await reports.ToPanelReportDto(classificationRepository, cancellationToken)];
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
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Report {ClientReportId} already exists (id {Id}) — retrying",
                    meta.ClientReportId,
                    existing.Id
                );
            }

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
                "Incorrect SHA-256: phone {Client}, server {Server}",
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

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Przyjęto zgłoszenie {Id} ({Kind}, {Size} B) od {User}",
                report.Id,
                type.Kind,
                stored.SizeBytes,
                me.Id
            );
        }

        try
        {
            var panelDto = await GetPanelReport(1, cancellationToken);
            await hubContext.Clients.All.ReportCreated(panelDto.Single());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not report panel about report {Id}", report.Id);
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
            logger.LogWarning(ex, "Could not notify panel about report change. {Id}", report.Id);
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Report {Id}: {From} → {To} (operator {User})",
                report.Id,
                oldStatus,
                newStatus,
                me.Id
            );
        }

        return ReportServiceResultStatus.OK;
    }

    private static Dictionary<string, string[]> Validate(CreateReportMetadata m)
    {
        var errors = new Dictionary<string, string[]>();

        if (m.ClientReportId == Guid.Empty)
        {
            errors["clientReportId"] = ["No report id."];
        }

        if (m.Latitude is < -90 or > 90 || m.Longitude is < -180 or > 180)
        {
            errors["location"] = ["Location abroad."];
        }

        if (m.CapturedAtUtc.Kind != DateTimeKind.Utc)
        {
            errors["capturedAtUtc"] = ["Time must be UTC."];
        }
        else if (m.CapturedAtUtc > DateTime.UtcNow.AddMinutes(5))
        {
            errors["capturedAtUtc"] = ["Time of report is in future."];
        }
        else if (m.CapturedAtUtc < DateTime.UtcNow.AddDays(-1))
        {
            errors["capturedAtUtc"] = ["Report is older than one day."];
        }

        if (m.Description is { Length: > 500 })
        {
            errors["description"] = ["Description has to have maximum 500 characters."];
        }

        if (m.MediaSha256 is not { Length: 64 } || !m.MediaSha256.All(Uri.IsHexDigit))
        {
            errors["mediaSha256"] = ["Invalid control sum."];
        }

        return errors;
    }
}
