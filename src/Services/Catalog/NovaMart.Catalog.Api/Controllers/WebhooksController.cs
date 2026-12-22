using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace NovaMart.Catalog.Api.Controllers;

// WEBHOOK RECEIVER: another system calls us when something happens. We must verify who is calling.
[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController(IConfiguration config, ILogger<WebhooksController> logger) : ControllerBase
{
    [HttpPost("order-events")]
    public async Task<IActionResult> OrderEvent()
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync();

        var secret = config["Webhook:Secret"] ?? "";
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)));
        var given = Request.Headers["X-Signature"].ToString();

        if (secret.Length == 0 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(given)))
            return Unauthorized();

        logger.LogInformation("Webhook received: {Body}", body);
        return Ok();
    }
}
