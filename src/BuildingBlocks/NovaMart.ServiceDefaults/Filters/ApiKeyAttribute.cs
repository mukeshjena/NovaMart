using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NovaMart.ServiceDefaults.Filters;

// AUTHORIZATION FILTER: the first filter to run. Used for machine-to-machine calls.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ApiKeyAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["ApiKey"];
        var given = context.HttpContext.Request.Headers["X-Api-Key"].ToString();

        // Constant-time comparison, so response timing does not leak the key.
        if (string.IsNullOrEmpty(expected) || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(given)))
            context.Result = new UnauthorizedResult(); // setting Result stops the pipeline
    }
}
