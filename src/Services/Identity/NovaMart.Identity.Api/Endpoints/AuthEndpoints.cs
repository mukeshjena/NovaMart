using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using NovaMart.Identity.Api.Data;
using NovaMart.Identity.Api.Services;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Identity.Api.Endpoints;

public sealed record Credentials(string Email, string Password);
public sealed record AuthResponse(string AccessToken, int ExpiresIn, string Email, string[] Roles);
public sealed record SessionInfo(Guid SessionId, string Device, string IpAddress, DateTime SignedInUtc, bool Current);

// MINIMAL APIs: the other way to build endpoints (Catalog uses controllers).
public static class AuthEndpoints
{
    private const string CookieName = "nova_refresh";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").RequireRateLimiting("auth");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/logout", LogoutAsync).RequireAuthorization();
        group.MapGet("/sessions", SessionsAsync).RequireAuthorization();
        group.MapDelete("/sessions", RevokeAllAsync).RequireAuthorization();
        group.MapDelete("/sessions/{sessionId:guid}", RevokeOneAsync).RequireAuthorization();

        app.MapGet("/api/users", async (IdentityDbContext db) =>
                await db.Users.Select(u => new { u.Id, u.Email, Roles = u.Roles.Select(r => r.Name) }).ToListAsync())
            .RequireAuthorization(Policies.AdminOnly);      // role-based authorization
    }

    private static async Task<IResult> RegisterAsync(
        Credentials body, IdentityDbContext db, IPasswordHasher<User> hasher, CancellationToken ct)
    {
        var email = body.Email.Trim().ToLowerInvariant();
        if (!email.Contains('@') || body.Password.Length < 8)
            return Results.ValidationProblem(new Dictionary<string, string[]>
                { ["credentials"] = ["A valid email and a password of 8+ characters are required."] });

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return Results.Conflict(new { title = "Email already registered." });

        var user = new User { Email = email };
        user.PasswordHash = hasher.HashPassword(user, body.Password); // salted, slow PBKDF2 hash
        user.Roles.Add(await db.Roles.SingleAsync(r => r.Name == Roles.Customer, ct));
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/users/{user.Id}", new { user.Id, user.Email });
    }

    private static async Task<IResult> LoginAsync(
        Credentials body, HttpContext http, IdentityDbContext db, IPasswordHasher<User> hasher,
        TokenService tokens, CancellationToken ct)
    {
        var email = body.Email.Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Roles).SingleOrDefaultAsync(u => u.Email == email, ct); // EAGER loading

        if (user is null || user.LockedUntilUtc > DateTime.UtcNow)
            return Results.Unauthorized();   // same answer for "no such user" and "wrong password"

        if (hasher.VerifyHashedPassword(user, user.PasswordHash, body.Password) == PasswordVerificationResult.Failed)
        {
            if (++user.FailedLogins >= 5) { user.LockedUntilUtc = DateTime.UtcNow.AddMinutes(5); user.FailedLogins = 0; }
            await db.SaveChangesAsync(ct);
            return Results.Unauthorized();
        }

        user.FailedLogins = 0;
        return await IssueAsync(http, db, tokens, user, Guid.NewGuid(), ct);
    }

    // REFRESH TOKEN ROTATION: every refresh returns a NEW refresh token and retires the old one.
    private static async Task<IResult> RefreshAsync(
        HttpContext http, IdentityDbContext db, TokenService tokens, IDistributedCache cache, CancellationToken ct)
    {
        if (!http.Request.Cookies.TryGetValue(CookieName, out var raw)) return Results.Unauthorized();

        var hash = TokenService.Hash(raw);
        var stored = await db.RefreshTokens.Include(t => t.User).ThenInclude(u => u.Roles)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null || stored.ExpiresAtUtc < DateTime.UtcNow) return Results.Unauthorized();

        if (stored.RevokedAtUtc is not null)
        {
            // REUSE DETECTION: an old token came back, so it may be stolen. End the whole session.
            await RevokeSessionAsync(db, cache, stored.UserId, stored.SessionId, ct);
            return Results.Unauthorized();
        }

        stored.RevokedAtUtc = DateTime.UtcNow;
        return await IssueAsync(http, db, tokens, stored.User, stored.SessionId, ct);
    }

    private static async Task<IResult> IssueAsync(
        HttpContext http, IdentityDbContext db, TokenService tokens, User user, Guid sessionId, CancellationToken ct)
    {
        var raw = TokenService.NewRefreshToken();
        var expires = DateTime.UtcNow.AddDays(14);
        var device = http.Request.Headers.UserAgent.ToString();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            SessionId = sessionId,
            TokenHash = TokenService.Hash(raw),
            Device = device.Length > 300 ? device[..300] : device, // range operator
            IpAddress = http.Connection.RemoteIpAddress?.ToString() ?? "",
            ExpiresAtUtc = expires
        });
        await db.SaveChangesAsync(ct);

        // HttpOnly: JavaScript cannot read it (XSS protection). SameSite: CSRF protection.
        http.Response.Cookies.Append(CookieName, raw, new CookieOptions
        {
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth",
            Expires = expires
        });

        return Results.Ok(new AuthResponse(tokens.CreateAccessToken(user, sessionId), tokens.AccessSeconds,
            user.Email, user.Roles.Select(r => r.Name).ToArray()));
    }

    private static async Task<IResult> LogoutAsync(
        ClaimsPrincipal principal, HttpContext http, IdentityDbContext db, IDistributedCache cache, CancellationToken ct)
    {
        await RevokeSessionAsync(db, cache, principal.UserId(), Guid.Parse(principal.FindFirstValue("sid")!), ct);
        http.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/api/auth" });
        return Results.NoContent();
    }

    // "Where you are logged in", like the list in social media apps.
    private static async Task<IResult> SessionsAsync(ClaimsPrincipal principal, IdentityDbContext db, CancellationToken ct)
    {
        var userId = principal.UserId();
        var current = Guid.Parse(principal.FindFirstValue("sid")!);
        var active = await db.RefreshTokens.AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null && t.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        return Results.Ok(active.Select(t =>
            new SessionInfo(t.SessionId, t.Device, t.IpAddress, t.CreatedAtUtc, t.SessionId == current)));
    }

    private static async Task<IResult> RevokeOneAsync(
        Guid sessionId, ClaimsPrincipal principal, IdentityDbContext db, IDistributedCache cache, CancellationToken ct)
    {
        // The user id comes from the token, so nobody can end another person's session.
        await RevokeSessionAsync(db, cache, principal.UserId(), sessionId, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> RevokeAllAsync(
        ClaimsPrincipal principal, IdentityDbContext db, IDistributedCache cache, CancellationToken ct)
    {
        var userId = principal.UserId();
        var sessions = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .Select(t => t.SessionId).Distinct().ToListAsync(ct);

        foreach (var sessionId in sessions) await RevokeSessionAsync(db, cache, userId, sessionId, ct);
        return Results.NoContent();
    }

    private static async Task RevokeSessionAsync(
        IdentityDbContext db, IDistributedCache cache, Guid userId, Guid sessionId, CancellationToken ct)
    {
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.SessionId == sessionId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, DateTime.UtcNow), ct);

        // Keep the id only as long as an already-issued access token could still be alive.
        await cache.SetStringAsync(SessionKeys.Revoked(sessionId.ToString()), "1",
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15) }, ct);
    }
}
