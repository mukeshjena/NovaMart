using NovaMart.Catalog.Application.Products;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Api.GraphQL;

// GRAPHQL: one endpoint; the client asks for exactly the fields it wants (no over-fetching).
public sealed class Query
{
    public Task<PagedResult<ProductDto>> GetProducts(
        IDispatcher dispatcher, string? term, int page = 1, int pageSize = 10, CancellationToken ct = default) =>
        dispatcher.SendAsync(new SearchProductsQuery(new ProductFilter { Term = term, Page = page, PageSize = pageSize }), ct);

    public async Task<ProductDto?> GetProduct(Guid id, IDispatcher dispatcher, CancellationToken ct) =>
        (await dispatcher.SendAsync(new GetProductByIdQuery(id), ct)).Value;
}
