using System.Net;
using System.Text.Json;
using Zaliczenie.Contracts;
using Zaliczenie.Web.Exceptions;

namespace Zaliczenie.Web.Api;

public class DroneApiClient(HttpClient httpClient)
{
    public async Task<IReadOnlyList<PanelReportDto>> GetPanelReportsAsync(
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync("/panel/reports", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<PanelReportDto>>(cancellationToken)
            ?? [];
    }

    public async Task ChangeStatusAsync(
        long reportId,
        ChangeReportStatusRequest request,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/reports/{reportId}/status",
            request,
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string? detail = null;
        try
        {
            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken
            );

            if (doc.RootElement.TryGetProperty("detail", out var d))
            {
                detail = d.GetString();
            }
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
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/reports/{reportId}/media/{mediaId}",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return (
            await response.Content.ReadAsByteArrayAsync(cancellationToken),
            response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream"
        );
    }

    public async Task<IReadOnlyList<ClassificationDto>> GetClassificationsAsync(
        long reportId,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/reports/{reportId}/classifications",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<ClassificationDto>>(cancellationToken)
            ?? [];
    }

    public async Task ClassifyAsync(
        long reportId,
        ClassifyReportRequest request,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/reports/{reportId}/classifications",
            request,
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<AlertDto>> GetOpenAlertsAsync(
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            "/panel/alerts?openOnly=true",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<AlertDto>>(cancellationToken) ?? [];
    }

    public async Task AcknowledgeAlertAsync(
        long alertId,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.PostAsync(
            $"/panel/alerts/{alertId}/acknowledge",
            null,
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task ResolveAlertAsync(
        long alertId,
        bool falseAlarm,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"/panel/alerts/{alertId}/resolve",
            new ResolveAlertRequest(falseAlarm),
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<IotDeviceDto>> GetDevicesAsync(
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync("/panel/iot/devices", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<IotDeviceDto>>(cancellationToken)
            ?? [];
    }

    public async Task<IReadOnlyList<DeviceHealthDto>> GetDeviceHealthAsync(
        int deviceId,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/iot/devices/{deviceId}/health?take=20",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<DeviceHealthDto>>(cancellationToken)
            ?? [];
    }

    public async Task<IReadOnlyList<StationDto>> GetStationsAsync(
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync("/panel/iot/stations", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<StationDto>>(cancellationToken) ?? [];
    }

    public async Task<IReadOnlyList<TrackDto>> GetTracksAsync(
        int minutes = 30,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/iot/tracks?minutes={minutes}",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<TrackDto>>(cancellationToken) ?? [];
    }

    public async Task<IReadOnlyList<ClassificationDto>> GetTrackClassificationsAsync(
        long trackId,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"/panel/iot/tracks/{trackId}/classifications",
            cancellationToken
        );
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<ClassificationDto>>(cancellationToken)
            ?? [];
    }

    /// <summary>Operational counters; always current.</summary>
    public Task<DashboardLiveDto?> GetDashboardLiveAsync(
        CancellationToken cancellationToken = default
    )
    {
        return httpClient.GetFromJsonAsync<DashboardLiveDto>("/panel/dashboard", cancellationToken);
    }

    /// <summary>Analytics over the last <paramref name="hours"/> hours; cached by the API, may lag.</summary>
    public Task<DashboardTrendsDto?> GetDashboardTrendsAsync(
        int hours = 24,
        CancellationToken cancellationToken = default
    )
    {
        return httpClient.GetFromJsonAsync<DashboardTrendsDto>(
            $"/panel/dashboard/trends?hours={hours}",
            cancellationToken
        );
    }

    public async Task<List<AdminUserDto>> GetUsersAsync(
        string? search,
        string? role,
        CancellationToken cancellationToken = default
    )
    {
        var url =
            $"/admin/users?search={Uri.EscapeDataString(search ?? "")}"
            + (role is null ? "" : $"&role={role}");
        return await httpClient.GetFromJsonAsync<List<AdminUserDto>>(url, cancellationToken) ?? [];
    }

    public async Task SetUserRolesAsync(
        Guid id,
        string[] roles,
        CancellationToken cancellationToken = default
    )
    {
        (
            await httpClient.PutAsJsonAsync(
                $"/admin/users/{id}/roles",
                new SetRolesRequest(roles),
                cancellationToken
            )
        ).EnsureSuccessStatusCode();
    }

    public async Task SetUserActiveAsync(
        Guid id,
        bool active,
        string? reason,
        CancellationToken cancellationToken = default
    )
    {
        (
            await httpClient.PutAsJsonAsync(
                $"/admin/users/{id}/active",
                new SetActiveRequest(active, reason),
                cancellationToken
            )
        ).EnsureSuccessStatusCode();
    }

    public async Task<List<ClassificationQueueItemDto>> GetClassificationsAsync(
        string state,
        string? source,
        CancellationToken cancellationToken = default
    )
    {
        return await httpClient.GetFromJsonAsync<List<ClassificationQueueItemDto>>(
                $"/panel/classifications?state={state}"
                    + (source is null ? "" : $"&source={source}"),
                cancellationToken
            ) ?? [];
    }

    public async Task<HttpResponseMessage> ReviewClassificationAsync(
        long id,
        OfficerReviewRequest req,
        CancellationToken cancellationToken = default
    )
    {
        return await httpClient.PostAsJsonAsync(
            $"/panel/classifications/{id}/review",
            req,
            cancellationToken
        );
    }
}
