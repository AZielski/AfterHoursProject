using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Zaliczenie.Web;
using Zaliczenie.Web.Api;
using Zaliczenie.Web.Auth;
using Zaliczenie.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Do not advertise the server implementation.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.AddServiceDefaults();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.Services.AddOutputCache();

var kc = builder.Configuration.GetSection("Keycloak");

builder
    .Services.AddAuthentication(o =>
    {
        o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        o.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(
        CookieAuthenticationDefaults.AuthenticationScheme,
        o =>
        {
            o.Cookie.Name = "zaliczenie.auth";
            o.ExpireTimeSpan = TimeSpan.FromMinutes(55);
            o.SlidingExpiration = false;
            o.AccessDeniedPath = "/access-denied";
            o.Events.OnValidatePrincipal = CookieTokenRefresher.ValidateAsync;
        }
    )
    .AddKeycloakOpenIdConnect(
        serviceName: "keycloak",
        realm: kc["Realm"]!,
        options =>
        {
            options.ClientId = kc["ClientId"];
            options.ClientSecret = kc["ClientSecret"];

            options.ResponseType = "code";
            options.SaveTokens = true;
            options.GetClaimsFromUserInfoEndpoint = false;
            options.MapInboundClaims = false;
            options.TokenValidationParameters.NameClaimType = "name";
            options.TokenValidationParameters.RoleClaimType = "roles";
            options.SignedOutRedirectUri = "/";

            if (builder.Environment.IsDevelopment())
            {
                options.RequireHttpsMetadata = false;
            }
        }
    );

builder
    .Services.AddAuthorizationBuilder()
    .AddPolicy(
        AuthPolicies.Panel,
        p => p.RequireRole(AuthRoles.Operator, AuthRoles.Officer, AuthRoles.Admin)
    )
    .AddPolicy(AuthPolicies.Officer, p => p.RequireRole(AuthRoles.Officer, AuthRoles.Admin))
    .AddPolicy(AuthPolicies.Admin, p => p.RequireRole(AuthRoles.Admin));

builder.Services.AddCascadingAuthenticationState();

builder.Services.AddHttpContextAccessor();

builder.Services.AddTransient<AccessTokenHandler>();
builder.Services.AddScoped<PanelHubFactory>();

builder
    .Services.AddHttpClient<DroneApiClient>(client =>
    {
        client.BaseAddress = new("https+http://apiservice");
    })
    .AddHttpMessageHandler<AccessTokenHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseSecurityHeaders();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

app.UseOutputCache();

app.MapStaticAssets();

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.MapAuthEndpoints();
app.MapDefaultEndpoints();
app.MapPanelMediaEndpoints();

await app.RunAsync();
