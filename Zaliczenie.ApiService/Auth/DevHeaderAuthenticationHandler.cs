using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Auth;

/// <summary>
/// Development-only authentication through the <see cref="DevAuth.HeaderName"/> header. Accepts:
/// - a device GUID (mobile app without login) → resident,
/// - a username from the "DevAuth:Users" section (E2E tests) → roles configured for that user.
/// </summary>
public class DevHeaderAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevHeader";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(DevAuth.HeaderName, out var header))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var value = header.ToString().Trim();
        Claim[] claims;

        if (Guid.TryParse(value, out var deviceId))
        {
            claims =
            [
                new Claim("sub", $"device-{deviceId:N}"),
                new Claim("idp", "dev-device"),
                new Claim("name", $"Urządzenie {deviceId.ToString()[..8]}"),
                new Claim("roles", AuthRoles.Resident),
            ];
        }
        else
        {
            var roles = configuration.GetSection($"DevAuth:Users:{value}").Get<string[]>();

            if (roles is null || roles.Length == 0)
            {
                return Task.FromResult(
                    AuthenticateResult.Fail(
                        $"Nieprawidłowy nagłówek {DevAuth.HeaderName}: nieznany użytkownik '{value}'."
                    )
                );
            }

            claims =
            [
                new Claim("sub", $"dev-{value}"),
                new Claim("idp", "dev-user"),
                new Claim("name", value),
                .. roles.Select(r => new Claim("roles", r)),
            ];
        }

        var identity = new ClaimsIdentity(claims, SchemeName, nameType: "name", roleType: "roles");
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
