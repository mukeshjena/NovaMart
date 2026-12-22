using NovaMart.Catalog.Domain.Products;

namespace NovaMart.Catalog.Application.Products;

// DTO (Data Transfer Object): what the API returns. Domain objects never leave the service.
public sealed record ProductDto(
    Guid Id, string Name, string Sku, string Category, decimal Price, string Currency,
    int Stock, string Type, decimal ShippingCost, DateTime CreatedAtUtc);

public static class ProductMappings
{
    // EXTENSION METHOD: "this Product" lets you write product.ToDto().
    public static ProductDto ToDto(this Product p) => new(
        p.Id, p.Name, p.Sku, p.Category, p.Price.Amount, p.Price.Currency,
        p.Stock, p.Type, p.CalculateShippingCost().Amount, p.CreatedAtUtc); // runtime polymorphism
}
