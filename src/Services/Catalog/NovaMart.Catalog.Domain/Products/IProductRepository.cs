using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Domain.Products;

// "init" setters: values can be set only while the object is being created.
public sealed record ProductFilter
{
    public string? Term { get; init; }
    public List<string> Categories { get; init; } = [];   // collection expression
    public decimal? MinPrice { get; init; }               // nullable value type (Nullable<decimal>)
    public decimal? MaxPrice { get; init; }
    public string SortBy { get; init; } = "name";
    public bool Descending { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

// SOLID - DIP (Dependency Inversion): the inner layer owns the interface,
// the outer layer (Infrastructure) implements it.
public interface IProductRepository : IRepository<Product, Guid>
{
    Task<bool> SkuExistsAsync(string sku, CancellationToken ct);
    Task<PagedResult<Product>> SearchAsync(ProductFilter filter, CancellationToken ct);
}
