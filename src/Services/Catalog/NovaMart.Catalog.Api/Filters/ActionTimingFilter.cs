using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace NovaMart.Catalog.Api.Filters;

// FILTER vs MIDDLEWARE: middleware sees every HTTP request;
// an action filter runs only around controller actions and knows the action and its arguments.
public sealed class ActionTimingFilter(ILogger<ActionTimingFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var watch = Stopwatch.StartNew();   // before the action
        await next();                       // the action runs
        var ms = watch.Elapsed.TotalMilliseconds; // after the action

        context.HttpContext.Response.Headers["X-Action-Duration-Ms"] = ms.ToString("F2", CultureInfo.InvariantCulture);
        logger.LogDebug("{Action} finished in {Ms} ms", context.ActionDescriptor.DisplayName, ms);
    }
}
