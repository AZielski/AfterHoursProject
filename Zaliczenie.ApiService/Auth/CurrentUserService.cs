using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;

namespace Zaliczenie.ApiService.Auth;

/// <summary>
/// Łączy tożsamość z tokenu (sub z "mObywatela") z rekordem w tabeli users.
/// Przy pierwszym żądaniu użytkownika tworzy rekord, potem aktualizuje rolę i czas logowania.
/// PESEL-u celowo nie zapisujemy (minimalizacja danych, RODO) — jest dostępny w tokenie, gdy potrzebny.
/// </summary>
public class CurrentUserService(IHttpContextAccessor httpContextAccessor, AppDbContext db)
{
    private static readonly TimeSpan LastLoginUpdateInterval = TimeSpan.FromMinutes(5);

    private User? cached;

    public ClaimsPrincipal Principal =>
        httpContextAccessor.HttpContext?.User
        ?? throw new InvalidOperationException(
            "Brak HttpContext — CurrentUserService działa tylko w żądaniu HTTP."
        );

    public string Subject =>
        Principal.FindFirstValue("sub")
        ?? throw new InvalidOperationException("Token nie zawiera claimu 'sub'.");

    public string IdentityProvider => Principal.FindFirstValue("idp") ?? "mobywatel";

    public string? Pesel => Principal.FindFirstValue("pesel");

    public bool IsInRole(string role) => Principal.IsInRole(role);

    public async Task<User> GetOrCreateAsync(CancellationToken cancellationToken = default)
    {
        if (cached is not null)
            return cached;

        var subject = Subject;
        var provider = IdentityProvider;

        var user = await db.Users.SingleOrDefaultAsync(
            u => u.IdentityProvider == provider && u.ExternalSubject == subject,
            cancellationToken
        );

        var now = DateTime.UtcNow;

        if (user is null)
        {
            user = new User
            {
                IdentityProvider = provider,
                ExternalSubject = subject,
                CreatedAt = now,
            };
            db.Users.Add(user);
        }

        var role = ResolveRole();
        var name = Principal.FindFirstValue("name");
        var email = Principal.FindFirstValue("email");

        var changed =
            db.Entry(user).State == EntityState.Added
            || user.Role != role
            || user.DisplayName != name
            || user.Email != email
            || user.LastLoginAt is null
            || now - user.LastLoginAt > LastLoginUpdateInterval;

        if (changed)
        {
            user.Role = role;
            user.DisplayName = name;
            user.Email = email;
            user.LastLoginAt = now;
            await db.SaveChangesAsync(cancellationToken);
        }

        return cached = user;
    }

    private UserRole ResolveRole() =>
        IsInRole(AuthRoles.Admin) ? UserRole.Admin
        : IsInRole(AuthRoles.Officer) ? UserRole.Officer
        : IsInRole(AuthRoles.Operator) ? UserRole.Operator
        : UserRole.Resident;
}
