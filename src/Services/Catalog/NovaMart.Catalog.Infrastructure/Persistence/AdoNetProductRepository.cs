using System.Data;
using Microsoft.Data.SqlClient;
using NovaMart.Catalog.Domain.Products;
using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// ADO.NET: you write the SQL and map the rows yourself. More code than EF Core, full control.
// Same interface as the EF repository, so either can be plugged in (Liskov + Dependency Inversion).
public sealed class AdoNetProductRepository(string connectionString) : IProductRepository
{
    private const string Columns =
        "Id, Name, Sku, Category, Price, Currency, Stock, ProductType, WeightKg, CreatedAtUtc";

    // CONNECTION POOLING: "new SqlConnection" reuses a pooled connection, so open late, close early.
    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    private static ProductRow Map(SqlDataReader r) => new()
    {
        Id = r.GetGuid(0),
        Name = r.GetString(1),
        Sku = r.GetString(2),
        Category = r.GetString(3),
        Price = r.GetDecimal(4),
        Currency = r.GetString(5),
        Stock = r.GetInt32(6),
        ProductType = r.GetString(7),
        WeightKg = r.IsDBNull(8) ? null : r.GetDouble(8),   // always check for database NULL
        CreatedAtUtc = r.GetDateTime(9)
    };

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);    // disposed automatically
        await using var command = new SqlCommand(
            $"SELECT {Columns} FROM catalog.Products WHERE Id = @Id AND IsDeleted = 0", connection);
        // PARAMETERS stop SQL INJECTION. Never build SQL by joining user input into the string.
        command.Parameters.Add("@Id", SqlDbType.UniqueIdentifier).Value = id;

        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, ct);
        return await reader.ReadAsync(ct) ? Map(reader).ToDomain() : null;
    }

    public async Task<bool> SkuExistsAsync(string sku, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT COUNT(1) FROM catalog.Products WHERE Sku = @Sku AND IsDeleted = 0", connection);
        command.Parameters.Add("@Sku", SqlDbType.NVarChar, 50).Value = sku.Trim().ToUpperInvariant();
        return (int)(await command.ExecuteScalarAsync(ct))! > 0;  // ExecuteScalar: one value
    }

    public async Task<PagedResult<Product>> SearchAsync(ProductFilter f, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand("catalog.usp_SearchProducts", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        var p = command.Parameters;
        p.Add("@Term", SqlDbType.NVarChar, 200).Value = (object?)f.Term ?? DBNull.Value;
        p.Add("@CategoriesCsv", SqlDbType.NVarChar, -1).Value =
            f.Categories.Count > 0 ? string.Join(',', f.Categories) : DBNull.Value;
        p.Add("@MinPrice", SqlDbType.Decimal).Value = (object?)f.MinPrice ?? DBNull.Value;
        p.Add("@MaxPrice", SqlDbType.Decimal).Value = (object?)f.MaxPrice ?? DBNull.Value;
        p.Add("@SortBy", SqlDbType.NVarChar, 20).Value = f.SortBy;
        p.Add("@Descending", SqlDbType.Bit).Value = f.Descending;
        p.Add("@Page", SqlDbType.Int).Value = f.Page;
        p.Add("@PageSize", SqlDbType.Int).Value = f.PageSize;
        var total = p.Add("@Total", SqlDbType.Int);
        total.Direction = ParameterDirection.Output;

        var items = new List<Product>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct)) items.Add(Map(reader).ToDomain()); // forward-only stream
        } // the reader must be closed before an output parameter has its value

        return new PagedResult<Product>(items, f.Page, f.PageSize, (int)total.Value);
    }

    public Task AddAsync(Product entity, CancellationToken ct) => SaveAsync("catalog.usp_InsertProduct", entity, ct);

    public Task UpdateAsync(Product entity, CancellationToken ct) => SaveAsync("catalog.usp_UpdateProduct", entity, ct);

    public async Task DeleteAsync(Product entity, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(
            "UPDATE catalog.Products SET IsDeleted = 1 WHERE Id = @Id", connection);
        command.Parameters.Add("@Id", SqlDbType.UniqueIdentifier).Value = entity.Id;
        await command.ExecuteNonQueryAsync(ct);                  // ExecuteNonQuery: no rows back
    }

    private async Task SaveAsync(string procedure, Product entity, CancellationToken ct)
    {
        var row = new ProductRow { Id = entity.Id };
        row.CopyFrom(entity);

        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(procedure, connection) { CommandType = CommandType.StoredProcedure };
        var p = command.Parameters;
        p.Add("@Id", SqlDbType.UniqueIdentifier).Value = row.Id;
        p.Add("@Name", SqlDbType.NVarChar, 200).Value = row.Name;
        p.Add("@Sku", SqlDbType.NVarChar, 50).Value = row.Sku;
        p.Add("@Category", SqlDbType.NVarChar, 100).Value = row.Category;
        p.Add("@Price", SqlDbType.Decimal).Value = row.Price;
        p.Add("@Currency", SqlDbType.Char, 3).Value = row.Currency;
        p.Add("@Stock", SqlDbType.Int).Value = row.Stock;
        p.Add("@ProductType", SqlDbType.NVarChar, 20).Value = row.ProductType;
        p.Add("@WeightKg", SqlDbType.Float).Value = (object?)row.WeightKg ?? DBNull.Value;
        await command.ExecuteNonQueryAsync(ct);
    }
}
