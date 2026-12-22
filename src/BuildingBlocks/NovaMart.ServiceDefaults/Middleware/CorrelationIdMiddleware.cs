using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace NovaMart.ServiceDefaults.Middleware;

// CUSTOM MIDDLEWARE: gets the next step in its constructor and has an InvokeAsync method.
// A correlation id lets you follow one request across the logs of many microservices.
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private const string Header = "X-Correlation-Id"; // const: fixed at compile time

    public async Task InvokeAsync(HttpContext context)
    {
        var id = context.Request.Headers[Header].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
        context.Response.Headers[Header] = id;

        // "using" disposes the logging scope automatically (IDisposable).
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context); // pass the request on
        }
    }
}
