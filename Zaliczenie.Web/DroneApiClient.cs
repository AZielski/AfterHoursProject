using System.Net;
using System.Text.Json;
using Zaliczenie.Contracts;
using Zaliczenie.Web.Exceptions;

namespace Zaliczenie.Web;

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
}
