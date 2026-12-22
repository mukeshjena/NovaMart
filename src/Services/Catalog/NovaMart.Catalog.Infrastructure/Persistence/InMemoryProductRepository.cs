using System.Collections.Concurrent;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// Temporary storage in RAM. Phase 2 swaps in EF Core and ADO.NET versions of the same interface,
// and no code in Domain or Application changes. That is the point of DIP.
public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly ConcurrentDictionary<Guid, Product> _products = new();

    // STRATEGY PATTERN with a Dictionary of lambdas: add a sort option without if/else chains.
    private static readonly Dictionary<string, Func<Product, IComparable>> Sorters =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = p => p.Name,
            ["price"] = p => p.Price.Amount,   // decimal is BOXED here (value type to interface)
            ["stock"] = p => p.Stock
        };

    public InMemoryProductRepository()
    {
        Product[] seed = // ARRAY: fixed size
        [
            new PhysicalProduct(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Laptop Stand", "LAP-STD", "Accessories", Money.Of(1499), 25, 1.2),
            new PhysicalProduct(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Mechanical Keyboard", "KEY-MEC", "Accessories", Money.Of(3999), 10, 0.9),
            new DigitalProduct(Guid.Parse("33333333-3333-3333-3333-333333333333"), "C# Interview E-book", "BOOK-CS", "Books", Money.Of(299))
        ];
        foreach (var product in seed) _products[product.Id] = product;
    }

    public Task<Product?> GetByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(_products.GetValueOrDefault(id)); // no real I/O, so the task is already done

    public Task<bool> SkuExistsAsync(string sku, CancellationToken ct) =>
        Task.FromResult(_products.Values.Any(p => p.Sku.Equals(sku.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<PagedResult<Product>> SearchAsync(ProductFilter filter, CancellationToken ct)
    {
        IEnumerable<Product> query = _products.Values; // nothing runs yet

        if (!string.IsNullOrWhiteSpace(filter.Term))
            query = query.Where(p => p.Name.Contains(filter.Term, StringComparison.OrdinalIgnoreCase));

        if (filter.Categories.Count > 0)
        {
            var wanted = new HashSet<string>(filter.Categories, StringComparer.OrdinalIgnoreCase); // O(1) lookup
            query = query.Where(p => wanted.Contains(p.Category));
        }

        if (filter.MinPrice is { } min) query = query.Where(p => p.Price.Amount >= min);
        if (filter.MaxPrice is { } max) query = query.Where(p => p.Price.Amount <= max);

        var matches = query.ToList(); // the query executes once, here
        var sortKey = Sorters.TryGetValue(filter.SortBy, out var found) ? found : Sorters["name"];
        var ordered = filter.Descending ? matches.OrderByDescending(sortKey) : matches.OrderBy(sortKey);

        // PAGING: Skip + Take
        var items = ordered.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToList();

        return Task.FromResult(new PagedResult<Product>(items, filter.Page, filter.PageSize, matches.Count));
    }

    public Task AddAsync(Product entity, CancellationToken ct)
    {
        _products[entity.Id] = entity;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Product entity, CancellationToken ct) => AddAsync(entity, ct);

    public Task DeleteAsync(Product entity, CancellationToken ct)
    {
        _products.TryRemove(entity.Id, out _); // "_" discards a value we do not need
        return Task.CompletedTask;
    }
}
