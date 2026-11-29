namespace Zaliczenie.ApiService.Tests.Integration.Infrastructure;

public static class TestUsers
{
    public static HttpClient ClientAs(this ApiFactory factory, string sub, params string[] roles)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, sub);
        client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        return client;
    }

    public static HttpClient NewResident(this ApiFactory factory)
    {
        return factory.ClientAs($"res-{Guid.NewGuid():N}", "resident");
    }

    public static HttpClient NewOperator(this ApiFactory factory)
    {
        return factory.ClientAs($"op-{Guid.NewGuid():N}", "operator");
    }

    public static HttpClient NewOfficer(this ApiFactory factory)
    {
        return factory.ClientAs($"off-{Guid.NewGuid():N}", "officer", "operator");
    }
}
