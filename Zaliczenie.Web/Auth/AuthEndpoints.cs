using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;

namespace Zaliczenie.Web.Auth;

public static class AuthEndpoints
{
    public static IEndpointConventionBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/authentication");

        group
            .MapGet(
                "/login",
                (string? returnUrl) =>
                    TypedResults.Challenge(
                        Properties(returnUrl),
                        [OpenIdConnectDefaults.AuthenticationScheme]
                    )
            )
            .AllowAnonymous();

        group.MapPost(
            "/logout",
            ([FromForm] string? returnUrl) =>
                TypedResults.SignOut(
                    Properties(returnUrl),
                    [
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        OpenIdConnectDefaults.AuthenticationScheme,
                    ]
                )
        );

        return group;
    }

    private static AuthenticationProperties Properties(string? returnUrl)
    {
        var isLocal =
            !string.IsNullOrEmpty(returnUrl)
            && returnUrl.StartsWith('/')
            && !returnUrl.StartsWith("//")
            && !returnUrl.StartsWith("/\\");

        return new AuthenticationProperties { RedirectUri = isLocal ? returnUrl : "/" };
    }
}
