using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NovaMart.Identity.Api.Data;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Identity.Api.Services;

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _jwt = options.Value;

    public int AccessSeconds => _jwt.AccessMinutes * 60;

    // JWT = header.payload.signature. The payload is only ENCODED, not encrypted: put no secrets in it.
    public string CreateAccessToken(User user, Guid sessionId)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["email"] = user.Email,
            ["sid"] = sessionId.ToString(),
            ["role"] = user.Roles.Select(r => r.Name).ToArray()
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(_jwt.AccessMinutes),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
    }

    // A refresh token is just a long random value. It means nothing without the database.
    public static string NewRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
