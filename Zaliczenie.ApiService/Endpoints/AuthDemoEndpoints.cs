using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Data;

namespace Zaliczenie.ApiService.Endpoints;

public static class AuthDemoEndpoints
{
    public static IEndpointRouteBuilder MapAuthDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/me",
                async (CurrentUserService currentUser) =>
                {
                    var user = await currentUser.GetOrCreateAsync();
                    return TypedResults.Ok(
                        new
                        {
                            user.Id,
                            Role = user.Role.ToString(),
                            user.DisplayName,
                            user.Email,
                            user.IdentityProvider,
                            user.LastLoginAt,
                            TokenRoles = currentUser
                                .Principal.FindAll("roles")
                                .Select(c => c.Value),
                            PeselInToken = currentUser.Pesel is not null,
                        }
                    );
                }
            )
            .RequireAuthorization()
            .AddEndpointFilter<ActiveUserFilter>();

        app.MapPost(
                "/admin/users/{id:guid}/deactivate",
                async (Guid id, AppDbContext db) =>
                {
                    var user = await db.Users.FindAsync(id);

                    if (user is null)
                    {
                        return Results.NotFound();
                    }

                    user.IsActive = false;
                    await db.SaveChangesAsync();
                    return Results.NoContent();
                }
            )
            .RequireAuthorization(AuthPolicies.Admin)
            .AddEndpointFilter<ActiveUserFilter>();

        return app;
    }
}
