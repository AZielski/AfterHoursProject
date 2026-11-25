namespace Zaliczenie.Mobile.Services.Auth;

public static class AuthConfig
{
    public const string Authority = "http://10.0.2.2:8080/realms/mobywatel-mock";
    public const string ClientId = "zaliczenie-mobile";
    public const string RedirectUri = "zaliczenie://callback";
    public const string PostLogoutRedirectUri = "zaliczenie://logout";
    public const string Scope = "openid profile email offline_access";
}
