using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Behaviors;

// CROSS-CUTTING CONCERN: written once, applied to every command and query.
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> next, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            return await next();
        }
        finally // runs whether the handler succeeds or throws
        {
            // Structured logging: {Name} stays a searchable property, unlike string concatenation.
            logger.LogInformation("{Name} took {Ms} ms", typeof(TRequest).Name, watch.ElapsedMilliseconds);
        }
    }
}
