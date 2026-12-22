using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Catalog.Api.Controllers;

public sealed record DescribeRequest(string ProductName);

// A LOCAL LLM with Ollama, through its OpenAI-compatible API. Install Ollama, then: ollama pull llama3.2
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/products/ai")]
public sealed class AiController(IConfiguration config) : ControllerBase
{
    // One shared HttpClient: creating one per request can exhaust sockets.
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120) };

    [HttpPost("describe")]
    public async Task<IActionResult> Describe(DescribeRequest request, CancellationToken ct)
    {
        var baseUrl = config["Ollama:Url"] ?? "http://localhost:11434";
        var body = new
        {
            model = config["Ollama:Model"] ?? "llama3.2",
            stream = false,
            messages = new[]
            {
                // The SYSTEM message sets the rules; user input stays in the USER message.
                new { role = "system", content = "Write a two sentence product description. Do not invent specifications." },
                new { role = "user", content = request.ProductName }
            }
        };

        using var response = await Http.PostAsJsonAsync($"{baseUrl}/v1/chat/completions", body, ct);
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var text = json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        return Ok(new { description = text });
    }
}
