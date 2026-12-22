using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace NovaMart.ServiceDefaults.Filters;

// RESOURCE FILTER: runs before model binding, so it can stop a repeated request very early.
// IDEMPOTENCY: the client sends an Idempotency-Key; a retry or double click is not processed twice.
[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var key = request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            context.Result = new BadRequestObjectResult(new ProblemDetails { Title = "Idempotency-Key header is required." });
            return;
        }

        var cache = context.HttpContext.RequestServices.GetRequiredService<IDistributedCache>();
        var cacheKey = $"idem:{context.HttpContext.User.Identity?.Name}:{request.Path}:{key}";

        if (await cache.GetStringAsync(cacheKey) is not null)
        {
            context.Result = new ConflictObjectResult(new ProblemDetails { Title = "This request was already received." });
            return;
        }

        var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24) };
        await cache.SetStringAsync(cacheKey, "seen", options);

        var executed = await next();   // run the action

        // If it failed, forget the key so the client may try again.
        var failed = executed.Exception is not null || executed.Result is ObjectResult { StatusCode: >= 400 };
        if (failed) await cache.RemoveAsync(cacheKey);
    }
}
