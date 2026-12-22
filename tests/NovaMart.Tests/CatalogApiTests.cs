using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NovaMart.Catalog.Api.Controllers;

namespace NovaMart.Tests;

// INTEGRATION TESTS: the real API pipeline in memory (routing, filters, auth), without SQL or Redis.
public sealed class CatalogFactory : WebApplicationFactory<ProductsController>
{
    public const string Key = "test-only-signing-key-0123456789-abcdef"; // used only inside tests

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", Key);
        builder.UseSetting("Catalog:Persistence", "InMemory");
        builder.UseSetting("ConnectionStrings:Redis", "");
    }
}

public sealed class CatalogApiTests(CatalogFactory factory) : IClassFixture<CatalogFactory>
{
    private static object NewProduct(string sku) =>
        new { name = "Desk", sku, category = "Furniture", price = 500, stock = 3, type = "Physical", weightKg = 9.5 };

    [Fact]
    public async Task Anyone_can_read_products()
    {
        var response = await factory.CreateClient().GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Creating_without_a_token_is_unauthorized()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/products", NewProduct("T-1"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Customer", HttpStatusCode.Forbidden)]   // 401 = who are you?  403 = you may not
    [InlineData("Admin", HttpStatusCode.Created)]
    public async Task Only_admin_can_create(string role, HttpStatusCode expected)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(role));

        var response = await client.PostAsJsonAsync("/api/products", NewProduct($"T-{role}"));

        Assert.Equal(expected, response.StatusCode);
    }

    private static string TokenFor(string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "novamart",
        Audience = "novamart-clients",
        Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = role },
        Expires = DateTime.UtcNow.AddMinutes(5),
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(CatalogFactory.Key)), SecurityAlgorithms.HmacSha256)
    });
}
