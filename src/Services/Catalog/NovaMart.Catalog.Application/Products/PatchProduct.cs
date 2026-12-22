using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Products;

// PATCH = change only what was sent. null means "leave it as it is".
public sealed record PatchProductCommand(Guid Id, string? Name, string? Category, decimal? Price, int? Stock)
    : ICommand<Result<ProductDto>>;

public sealed class PatchProductHandler(IProductRepository repository)
    : IRequestHandler<PatchProductCommand, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> HandleAsync(PatchProductCommand c, CancellationToken ct)
    {
        var product = await repository.GetByIdAsync(c.Id, ct);
        if (product is null) return Result<ProductDto>.Failure(ProductErrors.NotFound(c.Id));

        // Build the price first, so an invalid price changes nothing at all.
        Money? price = c.Price is { } amount ? Money.Of(amount) : null;
        if (c.Stock is < 0) throw new DomainException("Stock cannot be negative.");

        // ?? = null-coalescing operator: use the left value unless it is null.
        product.UpdateDetails(c.Name ?? product.Name, c.Category ?? product.Category);
        if (price is { } newPrice) product.ChangePrice(newPrice);
        if (c.Stock is { } stock) product.SetStock(stock);

        await repository.UpdateAsync(product, ct);
        return Result<ProductDto>.Success(product.ToDto());
    }
}
