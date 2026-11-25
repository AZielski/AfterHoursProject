using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.SignalR.Client;
using Zaliczenie.Contracts;

namespace Zaliczenie.Web;

public sealed class PanelHubFactory(
    IConfiguration configuration,
    IHttpContextAccessor httpContextAccessor
)
{
    public async Task<HubConnection?> CreateAsync()
    {
        var apiUrl =
            configuration["services:apiservice:https:0"]
            ?? configuration["services:apiservice:http:0"];

        if (apiUrl is null)
        {
            return null;
        }

        var httpContext = httpContextAccessor.HttpContext;
        var accessToken = httpContext is null
            ? null
            : await httpContext.GetTokenAsync("access_token");

        return new HubConnectionBuilder()
            .WithUrl(
                $"{apiUrl}{ReportsHubContract.Path}",
                options => options.AccessTokenProvider = () => Task.FromResult(accessToken)
            )
            .WithAutomaticReconnect()
            .Build();
    }
}
