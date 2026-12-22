using System.Text.Json;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application.Products;

public static class ProductErrors
{
    public static Error NotFound(Guid id) => new(ErrorType.NotFound, $"Product {id} was not found.");
}

public sealed record GetProductByIdQuery(Guid Id) : IQuery<Result<ProductDto>>;

public sealed class GetProductByIdHandler(IProductRepository repository)
    : IRequestHandler<GetProductByIdQuery, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> HandleAsync(GetProductByIdQuery q, CancellationToken ct)
    {
        var product = await repository.GetByIdAsync(q.Id, ct);
        return product is null
            ? Result<ProductDto>.Failure(ProductErrors.NotFound(q.Id))
            : Result<ProductDto>.Success(product.ToDto());
    }
}

public sealed record SearchProductsQuery(ProductFilter Filter)
    : IQuery<PagedResult<ProductDto>>, ICacheableQuery
{
    // The whole filter is part of the key: different searches, different entries.
    public string CacheKey => "search:" + JsonSerializer.Serialize(Filter);
    public TimeSpan Ttl => TimeSpan.FromSeconds(60);
}

public sealed class SearchProductsHandler(IProductRepository repository)
    : IRequestHandler<SearchProductsQuery, PagedResult<ProductDto>>
{
    public async Task<PagedResult<ProductDto>> HandleAsync(SearchProductsQuery q, CancellationToken ct)
    {
        // "with" copies a record and changes a few values. Clamp protects the server.
        var filter = q.Filter with
        {
            Page = Math.Max(1, q.Filter.Page),
            PageSize = Math.Clamp(q.Filter.PageSize, 1, 100)
        };

        var page = await repository.SearchAsync(filter, ct);

        // LINQ Select = projection. ToList() runs the query now (before that it is DEFERRED).
        var items = page.Items.Select(p => p.ToDto()).ToList();
        return new PagedResult<ProductDto>(items, page.Page, page.PageSize, page.TotalCount);
    }
}
