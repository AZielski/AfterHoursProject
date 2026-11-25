using Duende.IdentityModel.Client;
using Duende.IdentityModel.OidcClient.Browser;

namespace Zaliczenie.Mobile.Services.Auth;

public class MauiAuthenticationBrowser : Duende.IdentityModel.OidcClient.Browser.IBrowser
{
    public async Task<BrowserResult> InvokeAsync(
        BrowserOptions options,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await WebAuthenticator.Default.AuthenticateAsync(
                new Uri(options.StartUrl),
                new Uri(options.EndUrl),
                cancellationToken: cancellationToken
            );

            var url = new RequestUrl(options.EndUrl).Create(new Parameters(result.Properties));

            return new BrowserResult { Response = url, ResultType = BrowserResultType.Success };
        }
        catch (TaskCanceledException)
        {
            return new BrowserResult
            {
                ResultType = BrowserResultType.UserCancel,
                Error = "UserCancel",
            };
        }
    }
}
