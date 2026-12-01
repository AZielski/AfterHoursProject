using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Zaliczenie.ApiService;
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

// Do not advertise the server implementation.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.AddServiceDefaults();

builder.AddAzureNpgsqlDbContext<AppDbContext>(
    "zaliczeniedb",
    configureDbContextOptions: o => o.UseSnakeCaseNamingConvention()
);

// Redis-backed IDistributedCache ("cache" resource from the AppHost) for dashboard trends.
builder.AddRedisDistributedCache("cache");

builder.AddDroneAuth();

builder.Services.AddProblemDetails();
builder.Services.AddSignalR();
builder.Services.AddMemoryCache();
builder.Services.AddControllers();

// Throttle the anonymous IoT ingress so a flood of envelopes cannot exhaust the crypto path.
// Keyed per remote IP; stations send on an interval, so the window is generous.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(
        RateLimitPolicies.IotIngest,
        context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }
            )
    );
});

builder
    .Services.AddApiVersioning(options =>
    {
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
        options.ApiVersionReader = ApiVersionReader.Combine(
            new HeaderApiVersionReader("X-Api-Version"),
            new QueryStringApiVersionReader("api-version")
        );
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
    });

var authority =
    builder.Configuration["Keycloak:Authority"]
    ?? $"{(builder.Configuration["services:keycloak:https:0"] ?? builder.Configuration["services:keycloak:http:0"] ?? "http://localhost:8080").TrimEnd('/')}/realms/{builder.Configuration["Keycloak:Realm"] ?? "mobywatel-mock"}";

builder.Services.AddOpenApi(
    "v1",
    options =>
    {
        options.AddDocumentTransformer(
            (document, context, ct) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??=
                    new Dictionary<string, IOpenApiSecurityScheme>();

                document.Components.SecuritySchemes["Keycloak"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.OAuth2,
                    Flows = new OpenApiOAuthFlows
                    {
                        AuthorizationCode = new OpenApiOAuthFlow
                        {
                            AuthorizationUrl = new Uri($"{authority}/protocol/openid-connect/auth"),
                            TokenUrl = new Uri($"{authority}/protocol/openid-connect/token"),
                            Scopes = new Dictionary<string, string>
                            {
                                ["openid"] = "OpenID",
                                ["profile"] = "Profil użytkownika",
                            },
                        },
                    },
                };

                document.Security ??= [];
                document.Security.Add(
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Keycloak", document)] =
                        [
                            "openid",
                            "profile",
                        ],
                    }
                );

                return Task.CompletedTask;
            }
        );
    }
);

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
builder.Services.AddTransient<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddTransient<IClassificationRepository, ClassificationRepository>();
builder.Services.AddTransient<IMediaRepository, MediaRepository>();
builder.Services.AddTransient<IReportRepository, ReportRepository>();
builder.Services.AddTransient<IReportStatusHistoryRepository, ReportStatusHistoryRepository>();
builder.Services.AddTransient<IReportService, ReportService>();
builder.Services.AddTransient<IAlertRepository, AlertRepository>();
builder.Services.AddTransient<IDevicesRepository, DevicesRepository>();
builder.Services.AddTransient<ITrackedObjectsRepository, TrackedObjectRepository>();
builder.Services.AddTransient<ITrackPointRepository, TrackPointRepository>();
builder.Services.AddTransient<IDashboardService, DashboardService>();
builder.Services.AddTransient<IUserRepository, UserRepository>();
builder.Services.AddTransient<IAdminService, AdminService>();
builder.Services.AddTransient<IClassificationService, ClassificationService>();
builder.Services.AddTransient<IBaseStationsRepository, BaseStationRepository>();
builder.Services.AddTransient<IDeviceHealthReportsRepository, DeviceHealthReportsRepository>();
builder.Services.AddTransient<IIotDevicesRepository, IotDevicesRepository>();
builder.Services.AddTransient<IIotService, IotService>();
builder.Services.AddScoped<ITrackingService, TrackingService>();
builder.Services.AddScoped<IThreatService, ThreatService>();

builder.Services.Configure<KeycloakAdminOptions>(builder.Configuration.GetSection("KeycloakAdmin"));
builder.Services.AddHttpClient("keycloak-admin");
builder.Services.AddSingleton<KeycloakAdminTokenProvider>();
builder.Services.AddHttpClient<KeycloakAdminClient>();

var app = builder.Build();
app.Services.GetRequiredService<IotKeyProvider>();

app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseRateLimiter();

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
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Zaliczenie API v1");
        options.OAuthClientId(builder.Configuration["Keycloak:SwaggerClientId"]);
        options.OAuthUsePkce();
        options.OAuthScopes("openid", "profile");
        options.EnablePersistAuthorization();
    });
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

await app.RunAsync();
