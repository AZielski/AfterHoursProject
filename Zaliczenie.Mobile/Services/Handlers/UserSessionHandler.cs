using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.Services.Handlers;

public class UserSessionHandler(IUserSession session) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        await session.ApplyAsync(request, cancellationToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
