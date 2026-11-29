using System.Net;
using Microsoft.Extensions.Options;
using NSubstitute;
using Zaliczenie.ApiService.Admin;

namespace Zaliczenie.ApiService.Tests.TestInfrastructure;

/// <summary>
/// In-memory stand-in for the Keycloak admin REST API. Answers the calls
/// <see cref="KeycloakAdminClient"/> makes and records every request for assertions.
/// </summary>
public sealed class FakeKeycloak : HttpMessageHandler
{
    private const string BaseUrl = "http://keycloak.test";
    private const string Realm = "test-realm";

    public Dictionary<string, List<string>> RoleMembers { get; } = [];

    public Dictionary<string, List<string>> UserRoles { get; } = [];

    public List<(HttpMethod Method, string Path, string Body)> Requests { get; } = [];

    public IEnumerable<(HttpMethod Method, string Path, string Body)> AdminCalls =>
        Requests.Where(r => !r.Path.EndsWith("/token"));

    public KeycloakAdminClient CreateClient()
    {
        var options = Options.Create(
            new KeycloakAdminOptions
            {
                BaseUrl = BaseUrl,
                Realm = Realm,
                ClientId = "admin-client",
                ClientSecret = "secret",
            }
        );

        var factory = Substitute.For<IHttpClientFactory>();
        factory
            .CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient(this, disposeHandler: false));

        return new KeycloakAdminClient(
            new HttpClient(this, disposeHandler: false),
            new KeycloakAdminTokenProvider(factory, options),
            options
        );
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var path = request.RequestUri!.AbsolutePath;
        var body = request.Content is null
            ? ""
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.Method, path, body));

        var adminPrefix = $"/admin/realms/{Realm}";
        var segments = path.StartsWith(adminPrefix)
            ? path[adminPrefix.Length..].Trim('/').Split('/')
            : [];

        return (request.Method.Method, segments) switch
        {
            ("POST", _) when path.EndsWith("/protocol/openid-connect/token") => Json(
                new { access_token = "test-token", expires_in = 300 }
            ),
            ("GET", ["roles", var role, "users"]) => Json(
                RoleMembers.GetValueOrDefault(role, []).Select(id => new { id, username = id })
            ),
            ("GET", ["roles", var role]) => Json(new { id = $"id-{role}", name = role }),
            ("GET", ["users", var id, "role-mappings", "realm"]) => Json(
                UserRoles.GetValueOrDefault(id, []).Select(r => new { id = $"id-{r}", name = r })
            ),
            ("POST" or "DELETE", ["users", _, "role-mappings", "realm"]) => NoContent(),
            ("PUT", ["users", _]) => NoContent(),
            ("POST", ["users", _, "logout"]) => NoContent(),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private static HttpResponseMessage Json<T>(T value)
    {
        return new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
    }

    private static HttpResponseMessage NoContent()
    {
        return new(HttpStatusCode.NoContent);
    }
}
