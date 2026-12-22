using Microsoft.EntityFrameworkCore;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Infrastructure.Persistence;

public sealed class EfProductRepository(CatalogDbContext db) : IProductRepository
{
    // COMPILED QUERY: LINQ is translated to SQL once and reused, useful on hot paths.
    private static readonly Func<CatalogDbContext, Guid, Task<ProductRow?>> ById =
        EF.CompileAsyncQuery((CatalogDbContext context, Guid id) =>
            context.Products.AsNoTracking().FirstOrDefault(p => p.Id == id));

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken ct) =>
        (await ById(db, id))?.ToDomain();

    public Task<bool> SkuExistsAsync(string sku, CancellationToken ct)
    {
        var normalized = sku.Trim().ToUpperInvariant();
        return db.Products.AnyAsync(p => p.Sku == normalized, ct); // SQL: IF EXISTS
    }

    public async Task<PagedResult<Product>> SearchAsync(ProductFilter filter, CancellationToken ct)
    {
        // IQueryable builds a SQL query in the database. IEnumerable would filter in memory.
        IQueryable<ProductRow> query = db.Products.AsNoTracking(); // no change tracking for reads

        if (!string.IsNullOrWhiteSpace(filter.Term)) query = query.Where(p => p.Name.Contains(filter.Term));
        if (filter.Categories.Count > 0) query = query.Where(p => filter.Categories.Contains(p.Category)); // IN (...)
        if (filter.MinPrice is { } min) query = query.Where(p => p.Price >= min);
        if (filter.MaxPrice is { } max) query = query.Where(p => p.Price <= max);

        var total = await query.CountAsync(ct);

        query = (filter.SortBy.ToLowerInvariant(), filter.Descending) switch // tuple pattern
        {
            ("price", false) => query.OrderBy(p => p.Price),
            ("price", true) => query.OrderByDescending(p => p.Price),
            ("stock", false) => query.OrderBy(p => p.Stock),
            ("stock", true) => query.OrderByDescending(p => p.Stock),
            (_, true) => query.OrderByDescending(p => p.Name),
            _ => query.OrderBy(p => p.Name)
        };

        var rows = await query.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);

        return new PagedResult<Product>(rows.Select(r => r.ToDomain()).ToList(), filter.Page, filter.PageSize, total);
    }

    public async Task AddAsync(Product entity, CancellationToken ct)
    {
        var row = new ProductRow { Id = entity.Id };
        row.CopyFrom(entity);
        await EnsureCategoryAsync(row.Category, ct);
        db.Products.Add(row);              // state: Added
        await db.SaveChangesAsync(ct);     // both INSERTs happen here, in ONE transaction
    }

    public async Task UpdateAsync(Product entity, CancellationToken ct)
    {
        var row = await db.Products.FirstOrDefaultAsync(p => p.Id == entity.Id, ct) // tracked
            ?? throw new ConcurrencyConflictException("The product was deleted by someone else.");
        row.CopyFrom(entity);
        row.UpdatedAtUtc = DateTime.UtcNow;
        await EnsureCategoryAsync(row.Category, ct);
        try
        {
            await db.SaveChangesAsync(ct); // UPDATE ... WHERE Id = @id AND RowVersion = @old
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("The product was changed by someone else. Reload and retry.");
        }
    }

    // ExecuteUpdate runs one UPDATE statement without loading the row first.
    public async Task DeleteAsync(Product entity, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == entity.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.IsDeleted, true), ct);

    private async Task EnsureCategoryAsync(string name, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Name == name, ct))
            db.Categories.Add(new CategoryRow { Name = name }); // saved by the caller's SaveChanges
    }
}
