using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.Contracts;

namespace Zaliczenie.ApiService.Auth;

public static class AuthSetup
{
    const string SmartScheme = "Smart";

    public static IHostApplicationBuilder AddDroneAuth(this IHostApplicationBuilder builder)
    {
        var auth = builder
            .Services.AddAuthentication(options =>
            {
                options.DefaultScheme = SmartScheme;
                options.DefaultChallengeScheme = SmartScheme;
            })
            .AddPolicyScheme(
                SmartScheme,
                "JWT albo nagłówek deweloperski",
                options =>
                {
                    options.ForwardDefaultSelector = context =>
                        builder.Environment.IsDevelopment()
                        && context.Request.Headers.ContainsKey(DevAuth.HeaderName)
                            ? DevHeaderAuthenticationHandler.SchemeName
                            : JwtBearerDefaults.AuthenticationScheme;
                }
            )
            .AddKeycloakJwtBearer(
                serviceName: "keycloak",
                realm: builder.Configuration["Keycloak:Realm"] ?? "mobywatel-mock",
                options =>
                {
                    options.Audience = "zaliczenie-api";
                    options.TokenValidationParameters.ValidIssuers =
                        builder
                            .Configuration.GetSection("Keycloak:AdditionalIssuers")
                            .Get<string[]>()
                        ?? [];
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters.NameClaimType = "name";
                    options.TokenValidationParameters.RoleClaimType = "roles";
                    if (builder.Environment.IsDevelopment())
                        options.RequireHttpsMetadata = false;
                }
            );

        if (builder.Environment.IsDevelopment())
        {
            auth.AddScheme<AuthenticationSchemeOptions, DevHeaderAuthenticationHandler>(
                DevHeaderAuthenticationHandler.SchemeName,
                null
            );
        }

        builder
            .Services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Resident, p => p.RequireRole(AuthRoles.Resident))
            .AddPolicy(
                AuthPolicies.Panel,
                p => p.RequireRole(AuthRoles.Operator, AuthRoles.Officer, AuthRoles.Admin)
            )
            .AddPolicy(AuthPolicies.Officer, p => p.RequireRole(AuthRoles.Officer, AuthRoles.Admin))
            .AddPolicy(AuthPolicies.Admin, p => p.RequireRole(AuthRoles.Admin));

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<CurrentUserService>();

        return builder;
    }
}
