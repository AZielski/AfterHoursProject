using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;

namespace Zaliczenie.ApiService.Tests.TestInfrastructure;

/// <summary>A real <see cref="CurrentUserService"/> for a fake logged-in user (claims as from Keycloak).</summary>
public static class TestCurrentUser
{
    public static CurrentUserService Create(
        AppDbContext db,
        string? subject = null,
        string name = "Test User",
        params string[] roles
    )
    {
        var claims = new List<Claim>
        {
            new("sub", subject ?? Guid.NewGuid().ToString()),
            new("name", name),
            new("email", $"{name.Replace(' ', '.').ToLowerInvariant()}@example.test"),
            new("idp", "mobywatel"),
        };
        claims.AddRange(roles.Select(r => new Claim("roles", r)));

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test", "name", "roles")),
        };

        return new CurrentUserService(new FixedHttpContextAccessor(httpContext), db);
    }

    /// <summary>
    /// The framework's HttpContextAccessor keeps the context in an AsyncLocal, so a user created
    /// in InitializeAsync (another async flow) would see no HttpContext inside the test method.
    /// This accessor just keeps it in a field.
    /// </summary>
    private sealed class FixedHttpContextAccessor(HttpContext context) : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; } = context;
    }
}
