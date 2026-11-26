using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Iot;
using Zaliczenie.ApiService.Threats;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Endpoints;

public static class IotEndpoints
{
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(2);

    public static IEndpointRouteBuilder MapIotEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/iot/messages", ReceiveAsync).AllowAnonymous();

        var panel = app.MapGroup("/panel/iot")
            .RequireAuthorization(AuthPolicies.Panel)
            .AddEndpointFilter<ActiveUserFilter>();

        panel.MapGet(
            "/devices",
            async (IotIngestionService iot, AppDbContext db, CancellationToken ct) =>
                TypedResults.Ok(
                    await iot.DevicesQuery(
                            db.IotDevices.OrderBy(d => d.BaseStation.Code)
                                .ThenBy(d => d.SerialNumber)
                        )
                        .ToListAsync(ct)
                )
        );

        panel.MapGet("/devices/{id:int}/health", GetHealthAsync);

        panel.MapGet(
            "/stations",
            async (AppDbContext db, CancellationToken ct) =>
                TypedResults.Ok(
                    await db
                        .BaseStations.OrderBy(s => s.Code)
                        .Select(s => new StationDto(
                            s.Code,
                            s.Name,
                            s.Latitude,
                            s.Longitude,
                            s.Devices.Count,
                            s.Devices.Count(d => d.Status == DeviceStatus.Online)
                        ))
                        .ToListAsync(ct)
                )
        );

        panel.MapGet(
            "/tracks",
            async (int? minutes, AppDbContext db, CancellationToken ct) =>
            {
                var since = DateTime.UtcNow.AddMinutes(-Math.Clamp(minutes ?? 30, 1, 24 * 60));
                return TypedResults.Ok(
                    await TrackQueries.LoadAsync(
                        db.TrackedObjects.Where(t => t.LastSeenAt >= since)
                            .OrderByDescending(t => t.LastSeenAt)
                            .Take(50),
                        ct
                    )
                );
            }
        );

        panel.MapGet(
            "/tracks/{id:long}/classifications",
            async (long id, ThreatAssessmentService threats, CancellationToken ct) =>
                TypedResults.Ok(await threats.TrackClassificationsQuery(id).ToListAsync(ct))
        );

        return app;
    }

    private static async Task<IResult> ReceiveAsync(
        EncryptedEnvelope envelope,
        IotKeyProvider keys,
        ReplayGuard replayGuard,
        IotIngestionService ingestion,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken
    )
    {
        var logger = loggerFactory.CreateLogger("Iot");

        if ((DateTime.UtcNow - envelope.SentAtUtc.ToUniversalTime()).Duration() > MaxClockSkew)
            return Rejected(
                "Znacznik czasu poza dopuszczalnym oknem (±2 min).",
                StatusCodes.Status401Unauthorized
            );

        try
        {
            switch (envelope.MessageType)
            {
                case IotMessageTypes.Register:
                {
                    var registration = IotEnvelopeCrypto.Open<StationRegistration>(
                        envelope,
                        keys.MasterKey
                    );

                    if (registration.StationCode != envelope.SenderId)
                    {
                        return Rejected(
                            "Kod stacji nie zgadza się z nadawcą.",
                            StatusCodes.Status401Unauthorized
                        );
                    }

                    if (!replayGuard.TryRegister(envelope.SenderId, envelope.Nonce))
                    {
                        return Rejected("Powtórzona wiadomość.", StatusCodes.Status409Conflict);
                    }

                    await ingestion.RegisterStationAsync(registration, cancellationToken);
                    break;
                }

                case IotMessageTypes.Telemetry:
                {
                    var telemetry = IotEnvelopeCrypto.Open<DeviceTelemetry>(
                        envelope,
                        keys.MasterKey
                    );

                    if (!replayGuard.TryRegister(envelope.SenderId, envelope.Nonce))
                    {
                        return Rejected("Powtórzona wiadomość.", StatusCodes.Status409Conflict);
                    }

                    if (!await ingestion.SaveTelemetryAsync(envelope, telemetry, cancellationToken))
                    {
                        return Rejected(
                            "Nieznane urządzenie — stacja musi się najpierw zarejestrować.",
                            StatusCodes.Status404NotFound
                        );
                    }

                    break;
                }

                case IotMessageTypes.Health:
                {
                    var health = IotEnvelopeCrypto.Open<DeviceHealth>(envelope, keys.MasterKey);

                    if (!replayGuard.TryRegister(envelope.SenderId, envelope.Nonce))
                    {
                        return Rejected("Powtórzona wiadomość.", StatusCodes.Status409Conflict);
                    }

                    if (
                        !await ingestion.SaveHealthAsync(
                            envelope.SenderId,
                            health,
                            cancellationToken
                        )
                    )
                    {
                        return Rejected(
                            "Nieznane urządzenie — stacja musi się najpierw zarejestrować.",
                            StatusCodes.Status404NotFound
                        );
                    }

                    break;
                }

                default:
                    return Rejected($"Nieznany typ wiadomości: {envelope.MessageType}.");
            }
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(
                "IoT: ODRZUCONO wiadomość od {Sender} ({Type}) — nie można odszyfrować: {Error}",
                envelope.SenderId,
                envelope.MessageType,
                ex.Message
            );

            return Rejected(
                "Nie można odszyfrować wiadomości — nieprawidłowy klucz albo dane zmienione w transmisji.",
                StatusCodes.Status401Unauthorized
            );
        }
        catch (FormatException)
        {
            return Rejected("Nieprawidłowe kodowanie Base64.");
        }

        return Results.Accepted();
    }

    private static async Task<IResult> GetHealthAsync(
        int id,
        int? take,
        AppDbContext db,
        CancellationToken ct
    )
    {
        var rows = await db
            .DeviceHealthReports.Where(h => h.DeviceId == id)
            .OrderByDescending(h => h.TestedAt)
            .Take(Math.Clamp(take ?? 20, 1, 200))
            .Select(h => new
            {
                h.TestedAt,
                h.Status,
                h.PowerOk,
                h.TemperatureC,
                h.LatencyMs,
                h.ErrorCode,
                h.Details,
            })
            .ToListAsync(ct);

        return TypedResults.Ok(
            rows.Select(h => new DeviceHealthDto(
                    h.TestedAt,
                    h.Status.ToString(),
                    h.PowerOk,
                    h.TemperatureC,
                    h.LatencyMs,
                    h.ErrorCode,
                    ReadMessage(h.Details)
                ))
                .ToList()
        );
    }

    private static string? ReadMessage(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static ProblemHttpResult Rejected(
        string detail,
        int statusCode = StatusCodes.Status400BadRequest
    ) =>
        TypedResults.Problem(
            title: "Wiadomość IoT odrzucona",
            detail: detail,
            statusCode: statusCode
        );
}
