using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

// API GATEWAY: one public address. It routes, load balances, rate limits and handles CORS.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddHealthChecks();

// CORS: which web origins may call this API from a browser.
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()
    .WithExposedHeaders("ETag", "X-Correlation-Id")));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // SLIDING WINDOW: 100 requests per 10 seconds for each client IP address.
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetSlidingWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new SlidingWindowRateLimiterOptions
                { PermitLimit = 100, Window = TimeSpan.FromSeconds(10), SegmentsPerWindow = 5 }));
});

var app = builder.Build();
app.UseCors();
app.UseRateLimiter();
app.MapHealthChecks("/health");
app.MapReverseProxy();
app.Run();
