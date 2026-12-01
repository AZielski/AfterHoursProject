using System.Net.Http.Headers;
using Duende.IdentityModel.OidcClient;
using Microsoft.Extensions.Logging;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.Services.Auth;

public sealed class OidcAuthService(ILogger<OidcAuthService> logger) : IUserSession
{
    private const string RefreshTokenKey = "auth_refresh_token";
    private const string IdTokenKey = "auth_id_token";
    private const string DisplayNameKey = "auth_display_name";

    private readonly OidcClient oidc = new(
        new OidcClientOptions
        {
            Authority = AuthConfig.Authority,
            ClientId = AuthConfig.ClientId,
            Scope = AuthConfig.Scope,
            RedirectUri = AuthConfig.RedirectUri,
            PostLogoutRedirectUri = AuthConfig.PostLogoutRedirectUri,
            Browser = new MauiAuthenticationBrowser(),
            Policy = new Policy { Discovery = new() { RequireHttps = false } },
        }
    );

    private readonly SemaphoreSlim refreshLock = new(1, 1);
    private string? accessToken;
    private DateTimeOffset accessTokenExpiresAt;
    public event EventHandler? SessionEnded;

    public bool IsLoggedIn { get; private set; }
    public string? DisplayName { get; private set; }

    public async Task<bool> LoginAsync()
    {
        var result = await oidc.LoginAsync(new LoginRequest());

        if (result.IsError)
        {
            if (result.Error == "UserCancel")
            {
                return false;
            }

            logger.LogWarning(
                "Logowanie: {Error} {Description}",
                result.Error,
                result.ErrorDescription
            );

            throw new AuthException(
                $"Logowanie nie powiodło się: {result.ErrorDescription ?? result.Error}"
            );
        }

        DisplayName =
            result.User.FindFirst("name")?.Value
            ?? result.User.FindFirst("preferred_username")?.Value;

        await StoreAsync(
            result.AccessToken,
            result.AccessTokenExpiration,
            result.RefreshToken,
            result.IdentityToken
        );

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Logowanie: zalogowano {Name}", DisplayName);
        }

        return true;
    }

    public async Task<bool> TryRestoreAsync()
    {
        var refreshToken = await SecureStorage.Default.GetAsync(RefreshTokenKey);

        if (string.IsNullOrEmpty(refreshToken))
        {
            return false;
        }

        DisplayName = await SecureStorage.Default.GetAsync(DisplayNameKey);
        IsLoggedIn = true;

        await GetAccessTokenAsync(CancellationToken.None);
        return IsLoggedIn;
    }

    public async Task LogoutAsync()
    {
        var idToken = await SecureStorage.Default.GetAsync(IdTokenKey);

        try
        {
            await oidc.LogoutAsync(new LogoutRequest { IdTokenHint = idToken });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Wylogowanie: Keycloak niedostępny — usuwam sesję lokalnie");
        }

        await ClearAsync(raiseEvent: false);
    }

    public async ValueTask ApplyAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var token = await GetAccessTokenAsync(cancellationToken);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (IsValid())
        {
            return accessToken;
        }

        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (IsValid())
            {
                return accessToken;
            }

            var refreshToken = await SecureStorage.Default.GetAsync(RefreshTokenKey);

            if (string.IsNullOrEmpty(refreshToken))
            {
                return null;
            }

            var result = await oidc.RefreshTokenAsync(
                refreshToken,
                cancellationToken: cancellationToken
            );

            if (result.IsError)
            {
                logger.LogWarning("Odświeżenie tokenu: {Error}", result.Error);

                if (result.Error == "invalid_grant")
                {
                    await ClearAsync(raiseEvent: true);
                }

                return null;
            }

            await StoreAsync(
                result.AccessToken,
                result.AccessTokenExpiration,
                result.RefreshToken ?? refreshToken,
                result.IdentityToken
            );
            return accessToken;
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private bool IsValid() =>
        accessToken is not null && DateTimeOffset.UtcNow < accessTokenExpiresAt.AddMinutes(-1);

    private async Task StoreAsync(
        string accessToken,
        DateTimeOffset expiresAt,
        string? refreshToken,
        string? idToken
    )
    {
        this.accessToken = accessToken;
        accessTokenExpiresAt = expiresAt;
        IsLoggedIn = true;

        if (refreshToken is not null)
        {
            await SecureStorage.Default.SetAsync(RefreshTokenKey, refreshToken);
        }

        if (idToken is not null)
        {
            await SecureStorage.Default.SetAsync(IdTokenKey, idToken);
        }

        if (DisplayName is not null)
        {
            await SecureStorage.Default.SetAsync(DisplayNameKey, DisplayName);
        }
    }

    private Task ClearAsync(bool raiseEvent)
    {
        accessToken = null;
        IsLoggedIn = false;
        DisplayName = null;
        SecureStorage.Default.Remove(RefreshTokenKey);
        SecureStorage.Default.Remove(IdTokenKey);
        SecureStorage.Default.Remove(DisplayNameKey);

        if (raiseEvent)
        {
            SessionEnded?.Invoke(this, EventArgs.Empty);
        }

        return Task.CompletedTask;
    }
}
