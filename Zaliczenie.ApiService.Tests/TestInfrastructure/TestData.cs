using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Tests.TestInfrastructure;

public static class TestData
{
    public static async Task<User> UserAsync(
        this AppDbContext db,
        string? displayName = null,
        string? email = null,
        UserRole role = UserRole.Resident
    )
    {
        var user = new User
        {
            IdentityProvider = "mobywatel",
            ExternalSubject = Guid.NewGuid().ToString(),
            DisplayName = displayName,
            Email = email,
            Role = role,
            CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Report> ReportAsync(
        this AppDbContext db,
        User reporter,
        ReportStatus status = ReportStatus.New,
        DateTime? reportedAt = null,
        Guid? clientReportId = null,
        string? description = "Dron nad blokiem"
    )
    {
        var report = new Report
        {
            ReporterId = reporter.Id,
            ReportedAt = reportedAt ?? DateTime.UtcNow,
            Latitude = 52.2297,
            Longitude = 21.0122,
            Status = status,
            Description = description,
            ClientReportId = clientReportId ?? Guid.NewGuid(),
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        return report;
    }

    public static async Task<MediaFile> MediaAsync(
        this AppDbContext db,
        Report report,
        MediaKind kind = MediaKind.Photo
    )
    {
        var media = new MediaFile
        {
            ReportId = report.Id,
            MediaType = kind,
            MimeType = kind == MediaKind.Photo ? "image/png" : "video/mp4",
            StorageUri = $"local://{Guid.NewGuid():N}",
            Sha256 = new string('a', 64),
            EncryptionKeyId = "test",
            SizeBytes = 100,
        };
        db.MediaFiles.Add(media);
        await db.SaveChangesAsync();
        return media;
    }

    public static async Task<Classification> AiClassificationAsync(
        this AppDbContext db,
        Report? report = null,
        TrackedObject? track = null,
        short level = 2,
        DateTime? createdAt = null
    )
    {
        var classification = new Classification
        {
            ReportId = report?.Id,
            TrackedObjectId = track?.Id,
            ThreatLevel = level,
            Source = ClassificationSource.Ai,
            AiModelName = "heuristic",
            AiModelVersion = "1",
            Confidence = 0.8f,
            ObjectType = "drone",
            Justification = "Powód testowy.",
            CreatedAt = createdAt ?? default,
        };
        db.Classifications.Add(classification);
        await db.SaveChangesAsync();
        return classification;
    }

    public static async Task<Classification> OfficerReviewAsync(
        this AppDbContext db,
        Classification ai,
        User officer,
        short level,
        DateTime? createdAt = null
    )
    {
        var review = new Classification
        {
            ReportId = ai.ReportId,
            TrackedObjectId = ai.TrackedObjectId,
            ThreatLevel = level,
            Source = ClassificationSource.Officer,
            OfficerId = officer.Id,
            BasedOnAiId = ai.Id,
            Justification = "Ocena oficera.",
            CreatedAt = createdAt ?? default,
        };
        db.Classifications.Add(review);
        await db.SaveChangesAsync();
        return review;
    }

    public static async Task<TrackedObject> TrackAsync(
        this AppDbContext db,
        TrackedObjectStatus status = TrackedObjectStatus.Active
    )
    {
        var track = new TrackedObject
        {
            Status = status,
            FirstSeenAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
        };
        db.TrackedObjects.Add(track);
        await db.SaveChangesAsync();
        return track;
    }

    public static async Task<Alert> AlertAsync(
        this AppDbContext db,
        Classification classification,
        bool acknowledged = false,
        bool resolved = false
    )
    {
        var alert = new Alert
        {
            ClassificationId = classification.Id,
            ThreatLevel = 3,
            Status =
                resolved ? AlertStatus.Resolved
                : acknowledged ? AlertStatus.Acknowledged
                : AlertStatus.New,
            AcknowledgedAt = acknowledged || resolved ? DateTime.UtcNow : null,
            ResolvedAt = resolved ? DateTime.UtcNow : null,
        };
        db.Alerts.Add(alert);
        await db.SaveChangesAsync();
        return alert;
    }

    public static async Task<BaseStation> StationWithDevicesAsync(
        this AppDbContext db,
        params DeviceStatus[] deviceStatuses
    )
    {
        var station = new BaseStation
        {
            Code = $"bs-{Guid.NewGuid():N}"[..12],
            Name = "Stacja testowa",
            Latitude = 52.23,
            Longitude = 21.01,
        };

        foreach (var status in deviceStatuses)
        {
            station.Devices.Add(
                new IotDevice
                {
                    DeviceType = IotDeviceType.Radar,
                    SerialNumber = $"sn-{Guid.NewGuid():N}",
                    EncryptionKeyId = "hkdf-sha256-v1",
                    Status = status,
                }
            );
        }

        db.BaseStations.Add(station);
        await db.SaveChangesAsync();
        return station;
    }

    public static async Task<BaseStation> StationAsync(
        this AppDbContext db,
        string code,
        string name = "Stacja testowa",
        params DeviceStatus[] deviceStatuses
    )
    {
        var station = await db.StationWithDevicesAsync(deviceStatuses);
        station.Code = code;
        station.Name = name;
        await db.SaveChangesAsync();
        return station;
    }

    public static async Task<DeviceHealthReport> HealthReportAsync(
        this AppDbContext db,
        IotDevice device,
        DateTime testedAt,
        HealthStatus status = HealthStatus.Ok,
        string? errorCode = null,
        float? temperatureC = 20,
        string? details = null
    )
    {
        var report = new DeviceHealthReport
        {
            DeviceId = device.Id,
            TestedAt = testedAt,
            Status = status,
            PowerOk = true,
            TemperatureC = temperatureC,
            LatencyMs = 10,
            ErrorCode = errorCode,
            Details = details,
        };
        db.DeviceHealthReports.Add(report);
        await db.SaveChangesAsync();
        return report;
    }

    /// <summary>
    /// Adds a point to a track. With <paramref name="detectedBy"/> it comes from that sensor;
    /// otherwise from a resident's report, because the database requires every point
    /// to have a source (ck_track_points_source).
    /// </summary>
    public static async Task<TrackPoint> TrackPointAsync(
        this AppDbContext db,
        TrackedObject track,
        DateTime observedAt,
        double latitude,
        double longitude,
        IotDevice? detectedBy = null
    )
    {
        Report? sourceReport = detectedBy is null
            ? await db.ReportAsync(await db.UserAsync(), reportedAt: observedAt)
            : null;

        var point = new TrackPoint
        {
            TrackedObjectId = track.Id,
            ObservedAt = observedAt,
            Latitude = latitude,
            Longitude = longitude,
            AltitudeM = 80,
            SpeedMps = 12,
            HeadingDeg = 90,
            Detection = detectedBy is null
                ? null
                : new SensorDetection { DeviceId = detectedBy.Id, DetectedAt = observedAt },
            ReportId = sourceReport?.Id,
        };
        db.TrackPoints.Add(point);
        await db.SaveChangesAsync();
        return point;
    }
}
