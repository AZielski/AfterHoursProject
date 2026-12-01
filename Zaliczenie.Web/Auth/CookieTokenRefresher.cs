using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace Zaliczenie.Web.Auth;

/// <summary>
/// Keycloak access tokens live 15 minutes, the auth cookie longer. On every request that
/// validates the cookie, refresh the tokens stored in it shortly before the access token expires.
/// If the refresh fails (e.g. the Keycloak session ended), the user is signed out and has to log in again.
/// </summary>
public static class CookieTokenRefresher
{
    private static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(1);

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var expiresAt = context.Properties.GetTokenValue("expires_at");

        if (
            expiresAt is not null
            && DateTimeOffset.TryParse(
                expiresAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var expires
            )
            && expires - DateTimeOffset.UtcNow > RefreshBefore
        )
        {
            return;
        }

        var refreshToken = context.Properties.GetTokenValue("refresh_token");
        var tokens = refreshToken is null ? null : await RefreshAsync(context, refreshToken);

        if (tokens is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme
            );
            return;
        }

        context.Properties.UpdateTokenValue("access_token", tokens.AccessToken);

        if (tokens.RefreshToken is not null)
        {
            context.Properties.UpdateTokenValue("refresh_token", tokens.RefreshToken);
        }

        if (tokens.IdToken is not null)
        {
            context.Properties.UpdateTokenValue("id_token", tokens.IdToken);
        }

        context.Properties.UpdateTokenValue(
            "expires_at",
            DateTimeOffset
                .UtcNow.AddSeconds(tokens.ExpiresIn)
                .ToString("o", CultureInfo.InvariantCulture)
        );

        context.ShouldRenew = true;
    }

    private static async Task<TokenResponse?> RefreshAsync(
        CookieValidatePrincipalContext context,
        string refreshToken
    )
    {
        var services = context.HttpContext.RequestServices;
        var logger = services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(CookieTokenRefresher));
        var options = services
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);

        try
        {
            var cancellationToken = context.HttpContext.RequestAborted;
            var configuration = await options.ConfigurationManager!.GetConfigurationAsync(
                cancellationToken
            );

            using var response = await options.Backchannel.PostAsync(
                configuration.TokenEndpoint,
                new FormUrlEncodedContent(
                    new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["client_id"] = options.ClientId!,
                        ["client_secret"] = options.ClientSecret!,
                        ["refresh_token"] = refreshToken,
                    }
                ),
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Token refresh rejected by Keycloak ({StatusCode}), signing the user out",
                        (int)response.StatusCode
                    );
                }
                return null;
            }

            return await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Token refresh failed, signing the user out");
            return null;
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("id_token")] string? IdToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn
    );
}
