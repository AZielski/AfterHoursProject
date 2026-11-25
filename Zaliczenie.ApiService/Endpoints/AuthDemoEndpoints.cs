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

        var resident = app.MapGroup("/reports")
            .RequireAuthorization(AuthPolicies.Resident)
            .AddEndpointFilter<ActiveUserFilter>();

        resident.MapGet(
            "/mine",
            async (CurrentUserService currentUser, AppDbContext db) =>
            {
                var me = await currentUser.GetOrCreateAsync();
                var reports = await db
                    .Reports.Where(r => r.ReporterId == me.Id)
                    .OrderByDescending(r => r.ReportedAt)
                    .Select(r => new
                    {
                        r.Id,
                        r.ReportedAt,
                        Status = r.Status.ToString(),
                        r.Latitude,
                        r.Longitude,
                    })
                    .ToListAsync();
                return TypedResults.Ok(reports);
            }
        );

        resident.MapGet(
            "/{id:long}",
            async (long id, CurrentUserService currentUser, AppDbContext db) =>
            {
                var me = await currentUser.GetOrCreateAsync();

                var report = await db
                    .Reports.Where(r => r.Id == id && r.ReporterId == me.Id)
                    .Select(r => new
                    {
                        r.Id,
                        r.ReportedAt,
                        r.ReceivedAt,
                        Status = r.Status.ToString(),
                        r.Latitude,
                        r.Longitude,
                        r.Description,
                        History = r
                            .StatusHistory.OrderBy(h => h.ChangedAt)
                            .Select(h => new
                            {
                                NewStatus = h.NewStatus.ToString(),
                                h.ChangedAt,
                                h.Comment,
                            }),
                    })
                    .SingleOrDefaultAsync();

                return report is null ? Results.NotFound() : Results.Ok(report);
            }
        );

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
