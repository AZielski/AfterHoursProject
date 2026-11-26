using System.Net;
using System.Text.Json;
using Zaliczenie.Contracts;
using Zaliczenie.Web.Exceptions;

namespace Zaliczenie.Web.Api;

public class DroneApiClient(HttpClient httpClient)
{
    public async Task<string> GetMeRawAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("/me", cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var authHeader = response.Headers.WwwAuthenticate.ToString();

        return $"HTTP {(int)response.StatusCode} {response.StatusCode}\n"
            + (string.IsNullOrEmpty(authHeader) ? "" : $"WWW-Authenticate: {authHeader}\n")
            + body;
    }

    public async Task<IReadOnlyList<PanelReportDto>> GetPanelReportsAsync(
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync("/panel/reports", ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<PanelReportDto>>(ct) ?? [];
    }

    public async Task ChangeStatusAsync(
        long reportId,
        ChangeReportStatusRequest request,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/reports/{reportId}/status",
            request,
            ct
        );
        await EnsureSuccessAsync(response, ct);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;

        string? detail = null;
        try
        {
            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct),
                cancellationToken: ct
            );
            if (doc.RootElement.TryGetProperty("detail", out var d))
                detail = d.GetString();
        }
        catch (JsonException) { }

        throw new ApiException(
            response.StatusCode switch
            {
                HttpStatusCode.Unauthorized =>
                    "API odrzuciło token. Wyloguj się i zaloguj ponownie.",
                HttpStatusCode.Forbidden => "Brak uprawnień do tej operacji.",
                _ => detail ?? $"Błąd API (HTTP {(int)response.StatusCode}).",
            },
            (int)response.StatusCode
        );
    }

    public async Task<(byte[] Content, string ContentType)> GetMediaAsync(
        long reportId,
        long mediaId,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync($"/reports/{reportId}/media/{mediaId}", ct);
        await EnsureSuccessAsync(response, ct);
        return (
            await response.Content.ReadAsByteArrayAsync(ct),
            response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream"
        );
    }

    public async Task<IReadOnlyList<ClassificationDto>> GetClassificationsAsync(
        long reportId,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/reports/{reportId}/classifications",
            ct
        );
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<ClassificationDto>>(ct) ?? [];
    }

    public async Task ClassifyAsync(
        long reportId,
        ClassifyReportRequest request,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/reports/{reportId}/classifications",
            request,
            ct
        );
        await EnsureSuccessAsync(response, ct);
    }

    public async Task<IReadOnlyList<AlertDto>> GetOpenAlertsAsync(CancellationToken ct = default)
    {
        using var response = await httpClient.GetAsync("/panel/alerts?openOnly=true", ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<AlertDto>>(ct) ?? [];
    }

    public async Task AcknowledgeAlertAsync(long alertId, CancellationToken ct = default)
    {
        using var response = await httpClient.PostAsync(
            $"/panel/alerts/{alertId}/acknowledge",
            null,
            ct
        );
        await EnsureSuccessAsync(response, ct);
    }

    public async Task ResolveAlertAsync(
        long alertId,
        bool falseAlarm,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/alerts/{alertId}/resolve",
            new ResolveAlertRequest(falseAlarm),
            ct
        );
        await EnsureSuccessAsync(response, ct);
    }

    public async Task<IReadOnlyList<IotDeviceDto>> GetDevicesAsync(CancellationToken ct = default)
    {
        using var response = await httpClient.GetAsync("/panel/iot/devices", ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<IotDeviceDto>>(ct) ?? [];
    }

    public async Task<IReadOnlyList<DeviceHealthDto>> GetDeviceHealthAsync(
        int deviceId,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/iot/devices/{deviceId}/health?take=20",
            ct
        );
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<DeviceHealthDto>>(ct) ?? [];
    }

    public async Task<IReadOnlyList<StationDto>> GetStationsAsync(CancellationToken ct = default)
    {
        using var response = await httpClient.GetAsync("/panel/iot/stations", ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<StationDto>>(ct) ?? [];
    }

    public async Task<IReadOnlyList<TrackDto>> GetTracksAsync(
        int minutes = 30,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync($"/panel/iot/tracks?minutes={minutes}", ct);
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<TrackDto>>(ct) ?? [];
    }

    public async Task<IReadOnlyList<ClassificationDto>> GetTrackClassificationsAsync(
        long trackId,
        CancellationToken ct = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/iot/tracks/{trackId}/classifications",
            ct
        );
        await EnsureSuccessAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<ClassificationDto>>(ct) ?? [];
    }

    public Task<DashboardStatsDto?> GetDashboardAsync(
        int hours = 24,
        CancellationToken ct = default
    )
    {
        return httpClient.GetFromJsonAsync<DashboardStatsDto>(
            $"/panel/dashboard?hours={hours}",
            ct
        );
    }
}
