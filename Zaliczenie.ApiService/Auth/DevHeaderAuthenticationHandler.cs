using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Auth;

public class DevHeaderAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevHeader";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(DevAuth.HeaderName, out var value))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!Guid.TryParse(value, out var deviceId))
        {
            return Task.FromResult(
                AuthenticateResult.Fail($"Nieprawidłowy nagłówek {DevAuth.HeaderName}.")
            );
        }

        var claims = new[]
        {
            new Claim("sub", $"device-{deviceId:N}"),
            new Claim("idp", "dev-device"),
            new Claim("name", $"Urządzenie {deviceId.ToString()[..8]}"),
            new Claim("roles", AuthRoles.Resident),
        };

        var identity = new ClaimsIdentity(claims, SchemeName, nameType: "name", roleType: "roles");
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
