using System.Diagnostics;

namespace Zaliczenie.Mobile.Services;

public class DroneApiClient(HttpClient httpClient)
{
    public async Task<string> PingAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        using var response = await httpClient.GetAsync("/ping", cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        return $"HTTP {(int)response.StatusCode} w {stopwatch.ElapsedMilliseconds} ms\n"
            + $"Faktyczny adres: {response.RequestMessage?.RequestUri}\n\n{body}";
    }
}
