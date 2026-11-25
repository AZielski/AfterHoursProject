using System.Net;
using System.Text.Json;
using Zaliczenie.Contracts;

namespace Zaliczenie.BaseStation;

public sealed class IotUplinkClient(
    HttpClient httpClient,
    StationKeys keys,
    ILogger<IotUplinkClient> logger
)
{
    public async Task<bool> SendAsync<T>(
        string senderId,
        string messageType,
        T payload,
        CancellationToken cancellationToken
    )
    {
        var envelope = IotEnvelopeCrypto.Seal(
            payload,
            senderId,
            messageType,
            keys.MasterKey,
            DateTime.UtcNow
        );

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/iot/messages",
                envelope,
                JsonSerializerOptions.Web,
                cancellationToken
            );

            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict)
            {
                return true;
            }

            logger.LogWarning(
                "Uplink: {Type} od {Sender} odrzucone przez centrum: HTTP {Status}",
                messageType,
                senderId,
                (int)response.StatusCode
            );

            return false;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("Uplink: brak połączenia z centrum ({Message})", ex.Message);
            return false;
        }
    }
}
