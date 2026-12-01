using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportStatusHistory> ReportStatusHistory => Set<ReportStatusHistory>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    public DbSet<BaseStation> BaseStations => Set<BaseStation>();
    public DbSet<IotDevice> IotDevices => Set<IotDevice>();
    public DbSet<DeviceHealthReport> DeviceHealthReports => Set<DeviceHealthReport>();
    public DbSet<SensorDataSegment> SensorDataSegments => Set<SensorDataSegment>();
    public DbSet<SensorDetection> SensorDetections => Set<SensorDetection>();

    public DbSet<TrackedObject> TrackedObjects => Set<TrackedObject>();
    public DbSet<TrackPoint> TrackPoints => Set<TrackPoint>();

    public DbSet<Classification> Classifications => Set<Classification>();
    public DbSet<Alert> Alerts => Set<Alert>();

    public DbSet<Decision> Decisions => Set<Decision>();
    public DbSet<FieldVerification> FieldVerifications => Set<FieldVerification>();
    public DbSet<NeutralizationPlan> NeutralizationPlans => Set<NeutralizationPlan>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(x => new { x.IdentityProvider, x.ExternalSubject }).IsUnique();
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<Incident>(e =>
        {
            e.HasIndex(x => x.CaseNumber).IsUnique();
            e.Property(x => x.OpenedAt).HasDefaultValueSql("now()");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_incidents_threat_level", "threat_level BETWEEN 0 AND 4");
                t.HasCheckConstraint(
                    "ck_incidents_closed",
                    "(status = 'Closed') = (closed_at IS NOT NULL)"
                );
            });
        });

        modelBuilder.Entity<Report>(e =>
        {
            e.HasOne(x => x.Reporter).WithMany(u => u.Reports).HasForeignKey(x => x.ReporterId);
            e.Property(x => x.ReceivedAt).HasDefaultValueSql("now()");
            e.Property(x => x.DeviceInfo).HasColumnType("jsonb");

            e.HasIndex(x => new { x.ReporterId, x.ReportedAt }).IsDescending(false, true);
            e.HasIndex(x => new { x.Status, x.ReceivedAt }).IsDescending(false, true);
            e.HasIndex(x => new { x.Latitude, x.Longitude });
            e.HasIndex(x => new { x.ReporterId, x.ClientReportId })
                .IsUnique()
                .HasFilter("client_report_id IS NOT NULL");

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_reports_lat", "latitude BETWEEN -90 AND 90");
                t.HasCheckConstraint("ck_reports_lon", "longitude BETWEEN -180 AND 180");
                t.HasCheckConstraint("ck_reports_heading", "device_heading_deg BETWEEN 0 AND 360");
            });
        });

        modelBuilder.Entity<ReportStatusHistory>(e =>
        {
            e.ToTable("report_status_history");
            e.Property(x => x.ChangedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<MediaFile>(e =>
        {
            e.Property(x => x.Sha256).IsFixedLength();
            e.Property(x => x.UploadedAt).HasDefaultValueSql("now()");
            e.ToTable(t =>
                t.HasCheckConstraint(
                    "ck_media_source",
                    "report_id IS NOT NULL OR segment_id IS NOT NULL"
                )
            );
        });

        modelBuilder.Entity<BaseStation>(e => e.HasIndex(x => x.Code).IsUnique());

        modelBuilder.Entity<IotDevice>(e => e.HasIndex(x => x.SerialNumber).IsUnique());

        modelBuilder.Entity<DeviceHealthReport>(e =>
        {
            e.Property(x => x.TestedAt).HasDefaultValueSql("now()");
            e.Property(x => x.Details).HasColumnType("jsonb");
            e.HasIndex(x => new { x.DeviceId, x.TestedAt }).IsDescending(false, true);
        });

        modelBuilder.Entity<SensorDataSegment>(e =>
        {
            e.Property(x => x.Sha256).IsFixedLength();
            e.Property(x => x.Metadata).HasColumnType("jsonb");
            e.HasIndex(x => new { x.DeviceId, x.StartedAt }).IsDescending(false, true);
            e.ToTable(t => t.HasCheckConstraint("ck_segments_time", "ended_at >= started_at"));
        });

        modelBuilder.Entity<SensorDetection>(e =>
        {
            e.Property(x => x.Raw).HasColumnType("jsonb");
            e.HasIndex(x => x.DetectedAt).IsDescending();
            e.ToTable(t =>
                t.HasCheckConstraint("ck_detections_confidence", "confidence BETWEEN 0 AND 1")
            );
        });

        modelBuilder.Entity<TrackedObject>(e =>
            e.ToTable(t =>
                t.HasCheckConstraint(
                    "ck_tracked_threat_level",
                    "current_threat_level BETWEEN 0 AND 4"
                )
            )
        );

        modelBuilder.Entity<TrackPoint>(e =>
        {
            e.HasIndex(x => new { x.TrackedObjectId, x.ObservedAt });
            e.ToTable(t =>
                t.HasCheckConstraint(
                    "ck_track_points_source",
                    "detection_id IS NOT NULL OR report_id IS NOT NULL"
                )
            );
        });

        modelBuilder.Entity<Classification>(e =>
        {
            e.HasOne(x => x.BasedOnAi).WithMany().HasForeignKey(x => x.BasedOnAiId);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "ck_classifications_threat_level",
                    "threat_level BETWEEN 0 AND 4"
                );
                t.HasCheckConstraint(
                    "ck_classifications_target",
                    "tracked_object_id IS NOT NULL OR report_id IS NOT NULL"
                );
                t.HasCheckConstraint(
                    "ck_classifications_source",
                    "(source = 'Ai' AND ai_model_name IS NOT NULL) OR "
                        + "(source = 'Officer' AND officer_id IS NOT NULL)"
                );
            });
        });

        modelBuilder.Entity<Alert>(e =>
        {
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => new { x.Status, x.CreatedAt })
                .IsDescending(false, true)
                .HasFilter("status IN ('New', 'Acknowledged')");
            e.ToTable(t =>
                t.HasCheckConstraint("ck_alerts_threat_level", "threat_level BETWEEN 3 AND 4")
            );
        });

        modelBuilder.Entity<Decision>(e =>
            e.Property(x => x.DecidedAt).HasDefaultValueSql("now()")
        );

        modelBuilder.Entity<FieldVerification>(e =>
            e.Property(x => x.OrderedAt).HasDefaultValueSql("now()")
        );

        modelBuilder.Entity<NeutralizationPlan>(e =>
        {
            e.Property(x => x.Parameters).HasColumnType("jsonb");
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_log");
            e.Property(x => x.OccurredAt).HasDefaultValueSql("now()");
            e.Property(x => x.Details).HasColumnType("jsonb");
            e.HasIndex(x => new { x.EntityType, x.EntityId });
        });

        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }

        modelBuilder
            .Entity<ReportStatusHistory>()
            .HasOne(x => x.Report)
            .WithMany(r => r.StatusHistory)
            .HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<MediaFile>()
            .HasOne(x => x.Report)
            .WithMany(r => r.MediaFiles)
            .HasForeignKey(x => x.ReportId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<TrackPoint>()
            .HasOne(x => x.TrackedObject)
            .WithMany(o => o.TrackPoints)
            .HasForeignKey(x => x.TrackedObjectId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
