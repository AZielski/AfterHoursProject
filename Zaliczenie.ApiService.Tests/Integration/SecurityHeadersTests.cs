using Zaliczenie.ApiService.Tests.Integration.Infrastructure;

namespace Zaliczenie.ApiService.Tests.Integration;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public class SecurityHeadersTests(ApiFactory api)
{
    [Fact]
    public async Task Response_CarriesBaselineSecurityHeaders_AndNoServerHeader()
    {
        var response = await api.CreateClient().GetAsync("/ping");

        Assert.Equal("nosniff", Value(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Value(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Value(response, "Referrer-Policy"));
        Assert.Equal("frame-ancestors 'none'", Value(response, "Content-Security-Policy"));
        Assert.False(response.Headers.Contains("Server"));
    }

    private static string? Value(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
            ? string.Join(" ", values)
            : null;
}
