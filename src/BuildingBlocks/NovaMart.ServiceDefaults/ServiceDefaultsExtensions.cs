using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NovaMart.ServiceDefaults.Middleware;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.ServiceDefaults;

// DRY (Don't Repeat Yourself): the set-up every service needs lives in one place.
public static class ServiceDefaultsExtensions
{
    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder)
    {
        builder.AddObservability();

        var redis = builder.Configuration.GetConnectionString("Redis");

        // Same interface (IDistributedCache) for Redis and memory: callers do not care which one.
        if (string.IsNullOrWhiteSpace(redis))
            builder.Services.AddDistributedMemoryCache();
        else
            builder.Services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "novamart:"; });

        builder.Services.AddJwtSecurity(builder.Configuration);
        builder.Services.AddHealthChecks().AddCheck<CacheHealthCheck>("cache", tags: ["ready"]);
        return builder;
    }

    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        app.UseObservability();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseAuthentication();   // must come before authorization
        app.UseAuthorization();
        app.MapHealthChecks("/health");
        // LIVENESS: is the process alive? READINESS: can it serve traffic (dependencies reachable)?
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });
        return app;
    }
}
