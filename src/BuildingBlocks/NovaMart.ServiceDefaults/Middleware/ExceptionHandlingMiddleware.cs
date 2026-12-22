using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.ServiceDefaults.Middleware;

// GLOBAL EXCEPTION HANDLING for every service: endpoints need no try/catch of their own.
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (RequestValidationException ex) // most specific catch blocks first
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, "Validation failed", string.Join(" ", ex.Errors));
        }
        catch (BusinessRuleException ex)
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, "Business rule broken", ex.Message);
        }
        catch (ConcurrencyConflictException ex)
        {
            await WriteAsync(context, StatusCodes.Status409Conflict, "Conflict", ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Unhandled error");
            // Never send stack traces to clients.
            await WriteAsync(context, StatusCodes.Status500InternalServerError, "Server error", "Something went wrong.");
        }
    }

    private static Task WriteAsync(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = status, Title = title, Detail = detail },
            options: null, contentType: "application/problem+json");
    }
}
