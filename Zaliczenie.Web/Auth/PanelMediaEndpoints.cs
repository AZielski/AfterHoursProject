using Zaliczenie.Web.Api;
using Zaliczenie.Web.Exceptions;

namespace Zaliczenie.Web.Auth;

public static class PanelMediaEndpoints
{
    public static IEndpointRouteBuilder MapPanelMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(
                "/panel-media/{reportId:long}/{mediaId:long}",
                async (long reportId, long mediaId, DroneApiClient api, CancellationToken ct) =>
                {
                    try
                    {
                        var (content, contentType) = await api.GetMediaAsync(reportId, mediaId, ct);
                        return Results.File(content, contentType, enableRangeProcessing: true);
                    }
                    catch (ApiException ex)
                    {
                        return Results.StatusCode(ex.StatusCode);
                    }
                }
            )
            .RequireAuthorization(AuthPolicies.Panel);

        return app;
    }
}
