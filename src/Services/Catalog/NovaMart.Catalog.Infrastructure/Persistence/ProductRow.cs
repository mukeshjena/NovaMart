using NovaMart.Catalog.Domain.Products;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// PERSISTENCE MODEL: the shape of the table. The domain object stays free of database concerns.
public sealed class ProductRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public string Currency { get; set; } = "INR";
    public int Stock { get; set; }
    public string ProductType { get; set; } = "Physical";
    public double? WeightKg { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public bool IsDeleted { get; set; }                 // SOFT DELETE: hide, do not erase
    public byte[] RowVersion { get; set; } = [];        // SQL Server changes it on every update
}

// MAPPER: converts between the table shape and the domain object. Used by EF Core AND ADO.NET.
public static class ProductRowMapper
{
    public static Product ToDomain(this ProductRow row)
    {
        var price = Money.Of(row.Price, row.Currency.Trim());

        Product product = row.ProductType == "Digital"
            ? new DigitalProduct(row.Id, row.Name, row.Sku, row.Category, price) { CreatedAtUtc = row.CreatedAtUtc }
            : new PhysicalProduct(row.Id, row.Name, row.Sku, row.Category, price, row.Stock, row.WeightKg ?? 1)
                { CreatedAtUtc = row.CreatedAtUtc };

        product.ClearEvents();
        return product;
    }

    public static void CopyFrom(this ProductRow row, Product product)
    {
        row.Name = product.Name;
        row.Sku = product.Sku;
        row.Category = product.Category;
        row.Price = product.Price.Amount;
        row.Currency = product.Price.Currency;
        row.Stock = product.Stock;
        row.ProductType = product.Type;
        row.WeightKg = (product as PhysicalProduct)?.WeightKg; // "as" + "?." : null for digital
        row.CreatedAtUtc = product.CreatedAtUtc;
    }
}
