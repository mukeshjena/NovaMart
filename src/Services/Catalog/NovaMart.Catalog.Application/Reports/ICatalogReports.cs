namespace NovaMart.Catalog.Application.Reports;

public sealed record CategoryStock(string Category, long ProductCount, int TotalStock, decimal StockValue);
public sealed record LowStockItem(string Name, string Sku, int Stock);
public sealed record Dashboard(int Products, int Categories, IReadOnlyList<LowStockItem> LowStock);
public sealed record ImportRow(string Name, string Sku, string Category, decimal Price, int Stock);

// Reporting has its own small interface (Interface Segregation), separate from the repository.
public interface ICatalogReports
{
    Task<IReadOnlyList<CategoryStock>> CategoryStockAsync(CancellationToken ct);
    Task<IReadOnlyList<LowStockItem>> LowStockAsync(int threshold, CancellationToken ct);
    Task<Dashboard> DashboardAsync(CancellationToken ct);
    Task<int> ImportAsync(IReadOnlyList<ImportRow> rows, CancellationToken ct);
    Task<int> AdjustStockAsync(Guid productId, int delta, CancellationToken ct);
    Task<long> SeedPerformanceRowsAsync(int count, CancellationToken ct);
}
