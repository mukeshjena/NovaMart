using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Products;

// PUT = replace the whole editable state. Every field is required.
public sealed record UpdateProductCommand(Guid Id, string Name, string Category, decimal Price, int Stock)
    : ICommand<Result<ProductDto>>;

public sealed class UpdateProductValidator : IValidator<UpdateProductCommand>
{
    public IEnumerable<string> Validate(UpdateProductCommand c)
    {
        if (string.IsNullOrWhiteSpace(c.Name)) yield return "Name is required.";
        if (string.IsNullOrWhiteSpace(c.Category)) yield return "Category is required.";
        if (c.Price <= 0) yield return "Price must be greater than zero.";
        if (c.Stock < 0) yield return "Stock cannot be negative.";
    }
}

public sealed class UpdateProductHandler(IProductRepository repository)
    : IRequestHandler<UpdateProductCommand, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> HandleAsync(UpdateProductCommand c, CancellationToken ct)
    {
        var product = await repository.GetByIdAsync(c.Id, ct);
        if (product is null) return Result<ProductDto>.Failure(ProductErrors.NotFound(c.Id));

        product.UpdateDetails(c.Name, c.Category);
        product.ChangePrice(Money.Of(c.Price));
        product.SetStock(c.Stock);
        await repository.UpdateAsync(product, ct);
        return Result<ProductDto>.Success(product.ToDto());
    }
}
