using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Zaliczenie.Contracts;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.Services;

public class ReportsApiClient(HttpClient httpClient, ILogger<ReportsApiClient> logger)
{
    public async Task<CreateReportResponse> SubmitAsync(
        CreateReportMetadata metadata,
        CapturedMedia media,
        IProgress<double>? progress,
        CancellationToken cancellationToken
    )
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            throw new ReportSubmitException(
                "Brak połączenia z internetem. Zgłoszenie zostało zachowane — wyślij je, gdy złapiesz zasięg."
            );
        }

        await using var fileStream = File.OpenRead(media.FilePath);

        using var form = new MultipartFormDataContent();
        form.Add(
            new StringContent(
                JsonSerializer.Serialize(metadata, JsonSerializerOptions.Web),
                Encoding.UTF8,
                "application/json"
            ),
            "metadata"
        );

        var fileContent = new StreamContent(
            new ProgressStream(fileStream, media.SizeBytes, progress)
        );
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(media.ContentType);
        fileContent.Headers.ContentLength = media.SizeBytes;
        form.Add(fileContent, "file", Path.GetFileName(media.FilePath));

        HttpResponseMessage response;

        try
        {
            response = await httpClient.PostAsync("/reports", form, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Wysyłanie: brak połączenia z serwerem");
            throw new ReportSubmitException(
                "Nie udało się połączyć z serwerem. Zgłoszenie zostało zachowane — spróbuj ponownie."
            );
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ReportSubmitException(
                "Przekroczono czas wysyłania. Spróbuj ponownie, najlepiej w miejscu z lepszym zasięgiem."
            );
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<CreateReportResponse>(
                        JsonSerializerOptions.Web,
                        cancellationToken
                    ) ?? throw new ReportSubmitException("Serwer zwrócił pustą odpowiedź.");
            }

            var detail = await TryReadProblemAsync(response, cancellationToken);
            logger.LogWarning(
                "Wysyłanie: HTTP {Status}: {Detail}",
                (int)response.StatusCode,
                detail
            );

            throw new ReportSubmitException(
                response.StatusCode switch
                {
                    HttpStatusCode.RequestEntityTooLarge => "Plik jest za duży.",
                    HttpStatusCode.Unauthorized =>
                        "Sesja wygasła, Zaloguj się ponownie (zakładka konto)",
                    HttpStatusCode.Forbidden => "Brak uprawnień do tej operacji.",
                    >= HttpStatusCode.InternalServerError =>
                        "Błąd serwera. Spróbuj ponownie za chwilę.",
                    _ => detail ?? $"Serwer odrzucił zgłoszenie (HTTP {(int)response.StatusCode}).",
                }
            );
        }
    }

    private static async Task<string?> TryReadProblemAsync(
        HttpResponseMessage response,
        CancellationToken ct
    )
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(ct),
                cancellationToken: ct
            );
            var root = doc.RootElement;

            if (root.TryGetProperty("errors", out var errors))
            {
                return string.Join(
                    "\n",
                    errors
                        .EnumerateObject()
                        .SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString()))
                );
            }

            return root.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ReportSummaryDto>> GetMineAsync(CancellationToken ct = default)
    {
        using var response = await SendGetAsync("/reports/mine", ct);
        return await response.Content.ReadFromJsonAsync<List<ReportSummaryDto>>(
                JsonSerializerOptions.Web,
                ct
            ) ?? [];
    }

    public async Task<ReportDetailsDto> GetDetailsAsync(long id, CancellationToken ct = default)
    {
        using var response = await SendGetAsync($"/reports/{id}", ct);
        return await response.Content.ReadFromJsonAsync<ReportDetailsDto>(
                JsonSerializerOptions.Web,
                ct
            ) ?? throw new ReportsApiException("Serwer zwrócił pustą odpowiedź.");
    }

    public async Task<byte[]> GetMediaBytesAsync(
        long reportId,
        long mediaId,
        CancellationToken ct = default
    )
    {
        using var response = await SendGetAsync($"/reports/{reportId}/media/{mediaId}", ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task<string> DownloadMediaToCacheAsync(
        long reportId,
        long mediaId,
        string mimeType,
        CancellationToken ct = default
    )
    {
        var extension = mimeType switch
        {
            "video/mp4" => ".mp4",
            "video/3gpp" => ".3gp",
            "video/quicktime" => ".mov",
            "image/png" => ".png",
            _ => ".jpg",
        };

        var path = Path.Combine(
            FileSystem.CacheDirectory,
            $"report-{reportId}-{mediaId}{extension}"
        );

        if (File.Exists(path))
        {
            return path;
        }

        var bytes = await GetMediaBytesAsync(reportId, mediaId, ct);
        await File.WriteAllBytesAsync(path, bytes, ct);
        return path;
    }

    private async Task<HttpResponseMessage> SendGetAsync(string url, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await httpClient.GetAsync(url, ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "GET {Url}: brak połączenia", url);
            throw new ReportsApiException(
                "Nie udało się połączyć z serwerem. Sprawdź połączenie i spróbuj ponownie."
            );
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReportsApiException("Serwer nie odpowiada. Spróbuj ponownie za chwilę.");
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        logger.LogWarning("GET {Url}: HTTP {Status}", url, (int)response.StatusCode);
        var status = response.StatusCode;
        response.Dispose();

        throw new ReportsApiException(
            status switch
            {
                HttpStatusCode.NotFound => "Nie znaleziono zgłoszenia.",
                HttpStatusCode.Unauthorized =>
                    "Sesja wygasła, Zaloguj się ponownie (zakładka konto)",
                HttpStatusCode.Forbidden => "Brak uprawnień do tej operacji.",
                >= HttpStatusCode.InternalServerError =>
                    "Błąd serwera. Spróbuj ponownie za chwilę.",
                _ => $"Nieoczekiwany błąd (HTTP {(int)status}).",
            }
        );
    }
}
