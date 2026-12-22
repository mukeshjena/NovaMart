using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Behaviors;

// CACHE-ASIDE: look in the cache; if missing, run the handler and store the answer.
// Writes (commands) invalidate, so readers do not keep seeing old data.
public sealed class CachingBehavior<TRequest, TResponse>(
    IDistributedCache cache, ILogger<CachingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    private const string VersionKey = "catalog:version";

    // STAMPEDE PROTECTION: when an entry expires, only one caller rebuilds it; the rest wait.
    private static readonly SemaphoreSlim[] Locks =
        Enumerable.Range(0, 32).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> next, CancellationToken ct)
    {
        if (request is ICommand<TResponse>)
        {
            var response = await next();
            // VERSIONED KEYS: changing the version makes every old key unreachable at once.
            await cache.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"), ct);
            return response;
        }

        if (request is not ICacheableQuery cacheable) return await next();

        var version = await cache.GetStringAsync(VersionKey, ct) ?? "0";
        var key = $"catalog:{version}:{cacheable.CacheKey}";

        if (await ReadAsync(key, ct) is { } hit) return hit;

        var gate = Locks[(uint)key.GetHashCode() % Locks.Length];
        await gate.WaitAsync(ct);
        try
        {
            if (await ReadAsync(key, ct) is { } filledWhileWaiting) return filledWhileWaiting;

            logger.LogInformation("Cache miss {Key}", key);
            var response = await next();
            await cache.SetStringAsync(key, JsonSerializer.Serialize(response),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = cacheable.Ttl }, ct);
            return response;
        }
        finally
        {
            gate.Release(); // always release in finally
        }
    }

    private async Task<TResponse?> ReadAsync(string key, CancellationToken ct)
    {
        var json = await cache.GetStringAsync(key, ct);
        return json is null ? default : JsonSerializer.Deserialize<TResponse>(json);
    }
}
