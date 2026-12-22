namespace NovaMart.ServiceDefaults.Security;

// OPTIONS PATTERN: a typed class filled from the "Jwt" section of configuration.
public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "novamart";
    public string Audience { get; set; } = "novamart-clients";
    public string Key { get; set; } = "";          // SECRET, at least 32 characters. Never commit it.
    public int AccessMinutes { get; set; } = 10;   // access tokens are short-lived on purpose
}
