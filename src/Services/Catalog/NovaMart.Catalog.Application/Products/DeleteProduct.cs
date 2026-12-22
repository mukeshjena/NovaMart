using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Products;

public sealed record DeleteProductCommand(Guid Id) : ICommand<Result>;

public sealed class DeleteProductHandler(IProductRepository repository)
    : IRequestHandler<DeleteProductCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteProductCommand c, CancellationToken ct)
    {
        var product = await repository.GetByIdAsync(c.Id, ct);
        if (product is null) return Result.Failure(ProductErrors.NotFound(c.Id));

        await repository.DeleteAsync(product, ct);
        return Result.Success();
    }
}
