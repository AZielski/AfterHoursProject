namespace Zaliczenie.ApiService.Admin;

public sealed class KeycloakAdminOptions
{
    public string BaseUrl { get; set; } = "http://keycloak";
    public string Realm { get; set; } = "mobywatel-mock";
    public string ClientId { get; set; } = "zaliczenie-admin";
    public string ClientSecret { get; set; } = "";
}
