using System.Security.Cryptography;
using System.Text;

namespace NovaMart.Notification.Worker;

// TYPED HTTP CLIENT: HttpClientFactory gives us the HttpClient (no socket exhaustion).
public sealed class WebhookSender(HttpClient http, IConfiguration config, ILogger<WebhookSender> logger)
{
    public async Task SendAsync(string json, CancellationToken ct)
    {
        var url = config["Webhook:Url"];
        if (string.IsNullOrWhiteSpace(url)) return;

        var secret = Encoding.UTF8.GetBytes(config["Webhook:Secret"] ?? "");
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        // HMAC SIGNATURE: the receiver recomputes it to prove the message is ours and unchanged.
        request.Headers.Add("X-Signature",
            Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(json))));

        using var response = await http.SendAsync(request, ct);
        logger.LogInformation("Webhook answered {Status}", (int)response.StatusCode);
        response.EnsureSuccessStatusCode();
    }
}
