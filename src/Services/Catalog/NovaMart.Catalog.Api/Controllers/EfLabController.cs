using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaMart.Catalog.Infrastructure.Persistence;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Catalog.Api.Controllers;

public sealed record ProductByCategory(Guid Id, string Name, decimal Price, int Stock, decimal ShippingCost);

// A PRACTICE controller for EF Core and LINQ. It talks to EF directly, which real controllers should not.
// Works only when Catalog:Persistence = EfCore.
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/eflab")]
public sealed class EfLabController : ControllerBase
{
    // GROUP BY + projection: SQL returns only the columns asked for.
    [HttpGet("group-by")]
    public async Task<IActionResult> GroupByCategory([FromServices] CatalogDbContext db) =>
        Ok(await db.Products
            .GroupBy(p => p.Category)
            .Select(g => new { Category = g.Key, Count = g.Count(), Average = g.Average(p => p.Price), Top = g.Max(p => p.Price) })
            .OrderByDescending(x => x.Count)
            .ToListAsync());

    // LEFT JOIN written as a correlated sub-query: one round trip.
    [HttpGet("categories")]
    public async Task<IActionResult> CategoriesWithProducts([FromServices] CatalogDbContext db) =>
        Ok(await db.Categories
            .Select(c => new { c.Name, Products = db.Products.Where(p => p.Category == c.Name).Select(p => p.Name).ToList() })
            .AsSplitQuery()
            .ToListAsync());

    // THE N+1 PROBLEM: 1 query for categories, then 1 more for EACH category. Watch the SQL in the logs.
    [HttpGet("n-plus-one")]
    public async Task<IActionResult> NPlusOne([FromServices] CatalogDbContext db)
    {
        var result = new Dictionary<string, int>();
        foreach (var category in await db.Categories.ToListAsync())
            result[category.Name] = await db.Products.CountAsync(p => p.Category == category.Name); // bad
        return Ok(result);
    }

    // RAW SQL with EF: the interpolated value becomes a parameter, so this is injection-safe.
    [HttpGet("by-function/{category}")]
    public async Task<IActionResult> ByFunction(string category, [FromServices] CatalogDbContext db) =>
        Ok(await db.Database
            .SqlQuery<ProductByCategory>($"SELECT * FROM catalog.tvf_ProductsByCategory({category})")
            .ToListAsync());

    // EXPLICIT TRANSACTION. With EnableRetryOnFailure it must run inside the execution strategy.
    [HttpPost("raise-prices")]
    public async Task<IActionResult> RaisePrices(string category, decimal percent, [FromServices] CatalogDbContext db)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        var changed = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var rows = await db.Products
                .Where(p => p.Category == category)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.Price, p => p.Price * (1 + percent / 100)));
            await transaction.CommitAsync();
            return rows;
        });
        return Ok(new { changed });
    }
}
