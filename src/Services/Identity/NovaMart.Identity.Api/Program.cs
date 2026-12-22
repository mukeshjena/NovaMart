using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NovaMart.Identity.Api.Data;
using NovaMart.Identity.Api.Endpoints;
using NovaMart.Identity.Api.Services;
using NovaMart.ServiceDefaults;
using NovaMart.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

builder.Services.AddDbContext<IdentityDbContext>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("NovaMart"),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "identity")));
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// RATE LIMITING: slows down password guessing. 20 auth calls per minute per IP address.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseServiceDefaults();
app.UseRateLimiter();
app.MapAuthEndpoints();

await SeedAdminAsync(app);
app.Run();

// Creates the first admin from configuration (user-secrets). No password lives in the code.
static async Task SeedAdminAsync(WebApplication app)
{
    var email = app.Configuration["Seed:AdminEmail"];
    var password = app.Configuration["Seed:AdminPassword"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

    // A DbContext is SCOPED, so outside a request we create a scope ourselves.
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    if (await db.Users.AnyAsync(u => u.Email == email)) return;

    var admin = new User { Email = email.ToLowerInvariant() };
    admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(admin, password);
    admin.Roles.Add(await db.Roles.SingleAsync(r => r.Name == Roles.Admin));
    db.Users.Add(admin);
    await db.SaveChangesAsync();
}
