using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace NovaMart.ServiceDefaults.Security;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
}

public static class AuthExtensions
{
    // AUTHENTICATION = who are you? AUTHORIZATION = what may you do?
    public static IServiceCollection AddJwtSecurity(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
        if (jwt.Key.Length < 32)
            throw new InvalidOperationException("Set Jwt:Key (32+ characters) with user-secrets or an environment variable.");

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;              // keep the claim names as they are in the token
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
                options.Events = new JwtBearerEvents
                {
                    // A JWT cannot be "deleted", so a logged-out session id is remembered in the cache.
                    OnTokenValidated = async context =>
                    {
                        var sessionId = context.Principal?.FindFirstValue("sid");
                        var cache = context.HttpContext.RequestServices.GetRequiredService<IDistributedCache>();
                        if (sessionId is not null && await cache.GetStringAsync(SessionKeys.Revoked(sessionId)) is not null)
                            context.Fail("This session has been logged out.");
                    },
                    // WebSockets cannot send headers, so SignalR passes the token in the query string.
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.Request.Path.StartsWithSegments("/hubs"))
                            context.Token = token;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.Admin));

        return services;
    }

    // EXTENSION METHOD: reads the user id from the token.
    public static Guid UserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue("sub")!);
}

public static class SessionKeys
{
    public static string Revoked(string sessionId) => $"session:revoked:{sessionId}";
}
