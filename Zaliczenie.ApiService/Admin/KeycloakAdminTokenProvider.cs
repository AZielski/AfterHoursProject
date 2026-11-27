using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Zaliczenie.ApiService.Admin;

public sealed class KeycloakAdminTokenProvider(
    IHttpClientFactory factory,
    IOptions<KeycloakAdminOptions> options
)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? token;
    private DateTime expiresUtc;

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        if (token is not null && DateTime.UtcNow < expiresUtc)
        {
            return token;
        }

        await gate.WaitAsync(cancellationToken);

        try
        {
            if (token is not null && DateTime.UtcNow < expiresUtc)
            {
                return token;
            }

            var option = options.Value;
            using var http = factory.CreateClient("keycloak-admin");
            var resp = await http.PostAsync(
                $"{option.BaseUrl}/realms/{option.Realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "client_credentials",
                        ["client_id"] = option.ClientId,
                        ["client_secret"] = option.ClientSecret,
                    }
                ),
                cancellationToken
            );
            if (!resp.IsSuccessStatusCode)
            {
                var error = await resp.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"Keycloak token request for client '{option.ClientId}' failed: {(int)resp.StatusCode} {error}",
                    null,
                    resp.StatusCode
                );
            }

            var body =
                await resp.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                ?? throw new InvalidOperationException("Pusta odpowiedź tokenu");
            token = body.AccessToken;
            expiresUtc = DateTime.UtcNow.AddSeconds(body.ExpiresIn - 30);
            return token;
        }
        finally
        {
            gate.Release();
        }
    }

    // Keycloak returns snake_case fields (access_token, expires_in).
    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn
    );
}
