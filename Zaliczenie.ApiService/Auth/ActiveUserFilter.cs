namespace Zaliczenie.ApiService.Auth;

public class ActiveUserFilter(CurrentUserService currentUser) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next
    )
    {
        var user = await currentUser.GetOrCreateAsync(context.HttpContext.RequestAborted);

        if (!user.IsActive)
            return TypedResults.Problem(
                title: "Konto zablokowane",
                detail: "Konto zostało wyłączone przez administratora systemu.",
                statusCode: StatusCodes.Status403Forbidden
            );

        return await next(context);
    }
}
