using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace Zaliczenie.ApiService.Admin;

public sealed class KeycloakAdminClient(
    HttpClient http,
    KeycloakAdminTokenProvider tokens,
    IOptions<KeycloakAdminOptions> options
)
{
    private string Realm => $"{options.Value.BaseUrl}/admin/realms/{options.Value.Realm}";

    private async Task AuthAsync(CancellationToken ct) =>
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await tokens.GetAsync(ct)
        );

    public async Task<HashSet<string>> GetUserIdsInRoleAsync(
        string role,
        CancellationToken cancellationToken
    )
    {
        await AuthAsync(cancellationToken);
        var users =
            await http.GetFromJsonAsync<List<KcUser>>(
                $"{Realm}/roles/{role}/users?first=0&max=1000",
                cancellationToken
            ) ?? [];
        return [.. users.Select(u => u.Id)];
    }

    public async Task<string[]> GetUserRolesAsync(
        string userId,
        CancellationToken cancellationToken
    )
    {
        await AuthAsync(cancellationToken);
        var roles =
            await http.GetFromJsonAsync<List<KcRole>>(
                $"{Realm}/users/{userId}/role-mappings/realm",
                cancellationToken
            ) ?? [];
        return roles.Select(r => r.Name).ToArray();
    }

    public async Task AddRolesAsync(
        string userId,
        IEnumerable<string> roles,
        CancellationToken cancellationToken
    )
    {
        await ChangeRolesAsync(userId, roles, HttpMethod.Post, cancellationToken);
    }

    public async Task RemoveRolesAsync(
        string userId,
        IEnumerable<string> roles,
        CancellationToken cancellationToken
    )
    {
        await ChangeRolesAsync(userId, roles, HttpMethod.Delete, cancellationToken);
    }

    private async Task ChangeRolesAsync(
        string userId,
        IEnumerable<string> roles,
        HttpMethod method,
        CancellationToken cancellationToken
    )
    {
        var names = roles.ToList();

        if (names.Count == 0)
        {
            return;
        }

        await AuthAsync(cancellationToken);

        var reprs = new List<KcRole>();

        foreach (var name in names)
        {
            reprs.Add(
                await http.GetFromJsonAsync<KcRole>($"{Realm}/roles/{name}", cancellationToken)
                    ?? throw new InvalidOperationException($"Brak roli {name}")
            );
        }

        using var req = new HttpRequestMessage(
            method,
            $"{Realm}/users/{userId}/role-mappings/realm"
        )
        {
            Content = JsonContent.Create(reprs),
        };

        (await http.SendAsync(req, cancellationToken)).EnsureSuccessStatusCode();
    }

    public async Task SetEnabledAsync(string userId, bool enabled, CancellationToken ct)
    {
        await AuthAsync(ct);

        (
            await http.PutAsJsonAsync($"{Realm}/users/{userId}", new { enabled }, ct)
        ).EnsureSuccessStatusCode();

        if (!enabled)
        {
            (
                await http.PostAsync($"{Realm}/users/{userId}/logout", null, ct)
            ).EnsureSuccessStatusCode();
        }
    }

    private sealed record KcUser(string Id, string? Username);

    private sealed record KcRole(string Id, string Name);
}
