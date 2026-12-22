using Microsoft.Extensions.Logging;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Products;

public sealed record CreateProductCommand(
    string Name, string Sku, string Category, decimal Price,
    int Stock, string Type, double? WeightKg) : ICommand<Result<ProductDto>>;

public sealed class CreateProductValidator : IValidator<CreateProductCommand>
{
    public IEnumerable<string> Validate(CreateProductCommand c)
    {
        // ITERATOR: "yield return" produces one item at a time, only when asked.
        if (string.IsNullOrWhiteSpace(c.Name)) yield return "Name is required.";
        if (string.IsNullOrWhiteSpace(c.Sku)) yield return "Sku is required.";
        if (string.IsNullOrWhiteSpace(c.Category)) yield return "Category is required.";
        if (c.Price <= 0) yield return "Price must be greater than zero.";
        if (c.Stock < 0) yield return "Stock cannot be negative.";
        if (c.Type is not ("Physical" or "Digital")) yield return "Type must be Physical or Digital.";
        if (c.Type == "Physical" && c.WeightKg is not > 0) yield return "WeightKg is required for physical products.";
    }
}

// CONSTRUCTOR INJECTION: the handler asks for interfaces and never uses "new" on them.
public sealed class CreateProductHandler(IProductRepository repository, ILogger<CreateProductHandler> logger)
    : IRequestHandler<CreateProductCommand, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> HandleAsync(CreateProductCommand c, CancellationToken ct)
    {
        if (await repository.SkuExistsAsync(c.Sku, ct))
            return Result<ProductDto>.Failure(new Error(ErrorType.Conflict, $"SKU '{c.Sku}' already exists."));

        var id = Guid.CreateVersion7();   // time-ordered GUID, kinder to database indexes
        var price = Money.Of(c.Price);    // "var": the compiler infers the type, still static typing

        // SIMPLE FACTORY with a switch expression.
        Product product = c.Type switch
        {
            "Digital" => new DigitalProduct(id, c.Name, c.Sku, c.Category, price),
            _ => new PhysicalProduct(id, c.Name, c.Sku, c.Category, price, c.Stock, c.WeightKg!.Value)
        };

        await repository.AddAsync(product, ct);

        while (product.TryDequeueEvent(out var domainEvent)) // Phase 5 publishes these to Kafka
            logger.LogInformation("Domain event {Event}", domainEvent);

        return Result<ProductDto>.Success(product.ToDto());
    }
}
