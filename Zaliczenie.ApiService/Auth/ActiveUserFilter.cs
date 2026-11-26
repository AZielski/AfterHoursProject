using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Zaliczenie.ApiService.Auth;

public sealed class ActiveUserActionFilter(CurrentUserService currentUser) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next
    )
    {
        var user = await currentUser.GetOrCreateAsync(context.HttpContext.RequestAborted);

        if (!user.IsActive)
        {
            context.Result = new ObjectResult(
                new ProblemDetails
                {
                    Title = "Konto zablokowane",
                    Detail = "Konto zostało wyłączone przez administratora systemu.",
                    Status = StatusCodes.Status403Forbidden,
                }
            )
            {
                StatusCode = StatusCodes.Status403Forbidden,
            };
            return;
        }

        await next();
    }
}

public sealed class RequireActiveUserAttribute()
    : TypeFilterAttribute(typeof(ActiveUserActionFilter));
