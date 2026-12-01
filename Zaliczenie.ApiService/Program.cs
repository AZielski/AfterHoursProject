using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Admin;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Hubs;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Repositories.Interfaces;
using Zaliczenie.ApiService.Services;
using Zaliczenie.ApiService.Services.Interfaces;
using Zaliczenie.ApiService.Storage;
using Zaliczenie.ApiService.Storage.Interfaces;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.ApiService.Threats.Interfaces;
using Zaliczenie.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddAzureNpgsqlDbContext<AppDbContext>(
    "zaliczeniedb",
    configureDbContextOptions: o => o.UseSnakeCaseNamingConvention()
);

builder.AddDroneAuth();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddMemoryCache();
builder.Services.AddControllers();

builder.Services.AddAuthorizationBuilder().AddPolicy("Operator", p => p.RequireRole("operator"));

builder.Services.AddSingleton<IMediaStorage, LocalMediaStorage>();
builder.Services.AddSingleton<IThreatClassifier, HeuristicThreatClassifier>();
builder.Services.AddSingleton<ClassificationQueue>();
builder.Services.AddSingleton<IClassificationQueue>(sp =>
    sp.GetRequiredService<ClassificationQueue>()
);
builder.Services.AddHostedService<ClassificationWorker>();
builder.Services.AddSingleton<IotKeyProvider>();
builder.Services.AddSingleton<ReplayGuard>();
builder.Services.AddScoped<IotIngestionService>();
builder.Services.AddHostedService<DeviceWatchdog>();
builder.Services.AddScoped<TrackingService>();
builder.Services.AddTransient<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddTransient<IClassificationRepository, ClassificationRepository>();
builder.Services.AddTransient<IMediaRepository, MediaRepository>();
builder.Services.AddTransient<IReportRepository, ReportRepository>();
builder.Services.AddTransient<IReportStatusHistoryRepository, ReportStatusHistoryRepository>();
builder.Services.AddTransient<IReportService, ReportService>();
builder.Services.AddTransient<IAlertRepository, AlertRepository>();
builder.Services.AddTransient<IDevicesRepository, DevicesRepository>();
builder.Services.AddTransient<ITrackedObjectsRepository, TrackedObjectRepository>();
builder.Services.AddTransient<IDashboardService, DashboardService>();
builder.Services.AddTransient<IUserRepository, UserRepository>();
builder.Services.AddTransient<IAdminService, AdminService>();
builder.Services.AddTransient<IClassificationService, ClassificationService>();
builder.Services.AddTransient<IBaseStationsRepository, BaseStationRepository>();
builder.Services.AddTransient<IDeviceHealthReportsRepository, DeviceHealthReportsRepository>();
builder.Services.AddTransient<IIotDevicesRepository, IotDevicesRepository>();
builder.Services.AddTransient<IIotService, IotService>();
builder.Services.AddTransient<ITrackingService, TrackingService>();
builder.Services.AddTransient<IThreatService, ThreatService>();

builder.Services.Configure<KeycloakAdminOptions>(builder.Configuration.GetSection("KeycloakAdmin"));
builder.Services.AddHttpClient("keycloak-admin");
builder.Services.AddSingleton<KeycloakAdminTokenProvider>();
builder.Services.AddHttpClient<KeycloakAdminClient>();

var app = builder.Build();
app.Services.GetRequiredService<IotKeyProvider>();

app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var queue = scope.ServiceProvider.GetRequiredService<IClassificationQueue>();
    var unassessed = await db
        .Reports.Where(r =>
            !db.Classifications.Any(c => c.ReportId == r.Id && c.Source == ClassificationSource.Ai)
        )
        .Select(r => r.Id)
        .ToListAsync();

    foreach (var id in unassessed)
    {
        await queue.EnqueueAsync(id);
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapGet("/", () => "API service is running.");

app.MapGet(
    "/ping",
    () =>
        new
        {
            Status = "ok",
            Service = "Zaliczenie.ApiService",
            ServerTimeUtc = DateTime.UtcNow,
        }
);

app.MapDefaultEndpoints();
app.MapHub<ReportsHub>(ReportsHubContract.Path);

app.Run();

// Makes the top-level Program class public for WebApplicationFactory<Program> in integration tests.
public partial class Program;
