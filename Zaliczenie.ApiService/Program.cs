using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddNpgsqlDbContext<AppDbContext>(
    "zaliczeniedb",
    configureDbContextOptions: o => o.UseSnakeCaseNamingConvention()
);

builder.Services.AddProblemDetails();

builder.Services.AddOpenApi();

builder
    .Services.AddAuthentication()
    .AddKeycloakJwtBearer(
        serviceName: "keycloak",
        realm: "mobywatel-mock",
        options =>
        {
            options.Audience = "zaliczenie-api";
            options.RequireHttpsMetadata = false;
        }
    );

builder.Services.AddAuthorizationBuilder().AddPolicy("Operator", p => p.RequireRole("operator"));

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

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

app.Run();
