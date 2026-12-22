using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using NovaMart.Catalog.Application.Reports;
using NovaMart.Catalog.Domain.Products;

namespace NovaMart.Catalog.Infrastructure.Reports;

// A tour of ADO.NET: DataReader, DataAdapter + DataTable, multiple result sets,
// table-valued parameters, output parameters, transactions and SqlBulkCopy.
public sealed class AdoNetCatalogReports(string connectionString) : ICatalogReports
{
    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    // 1) DataReader: CONNECTED, forward-only, fastest way to read. Source is an indexed view.
    public async Task<IReadOnlyList<CategoryStock>> CategoryStockAsync(CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(
            "SELECT Category, ProductCount, TotalStock, StockValue FROM catalog.vw_CategoryStock WITH (NOEXPAND)",
            connection);
        await using var reader = await command.ExecuteReaderAsync(ct);

        var list = new List<CategoryStock>();
        while (await reader.ReadAsync(ct))
            list.Add(new(reader.GetString(0), reader.GetInt64(1), reader.GetInt32(2), reader.GetDecimal(3)));
        return list;
    }

    // 2) DataAdapter + DataTable: DISCONNECTED. Fill copies everything into memory.
    public async Task<IReadOnlyList<LowStockItem>> LowStockAsync(int threshold, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        using var adapter = new SqlDataAdapter(
            "SELECT Name, Sku, Stock FROM catalog.vw_ProductSummary WHERE ProductType = 'Physical' AND Stock <= @Max",
            connection);
        adapter.SelectCommand.Parameters.Add("@Max", SqlDbType.Int).Value = threshold;

        var table = new DataTable();
        adapter.Fill(table);

        return table.AsEnumerable() // LINQ over a DataTable
            .Select(r => new LowStockItem(r.Field<string>("Name")!, r.Field<string>("Sku")!, r.Field<int>("Stock")))
            .ToList();
    }

    // 3) One round trip, three result sets, moved through with NextResultAsync.
    public async Task<Dashboard> DashboardAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT COUNT(*) FROM catalog.Products WHERE IsDeleted = 0;
            SELECT COUNT(*) FROM catalog.Categories;
            SELECT TOP (5) Name, Sku, Stock FROM catalog.vw_ProductSummary WHERE ProductType = 'Physical' ORDER BY Stock;
            """;
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(ct);

        await reader.ReadAsync(ct);
        var products = reader.GetInt32(0);
        await reader.NextResultAsync(ct);
        await reader.ReadAsync(ct);
        var categories = reader.GetInt32(0);
        await reader.NextResultAsync(ct);

        var low = new List<LowStockItem>();
        while (await reader.ReadAsync(ct))
            low.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
        return new Dashboard(products, categories, low);
    }

    // 4) TABLE-VALUED PARAMETER: send many rows to a stored procedure in one call.
    public async Task<int> ImportAsync(IReadOnlyList<ImportRow> rows, CancellationToken ct)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(Guid));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Sku", typeof(string));
        table.Columns.Add("Category", typeof(string));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("Stock", typeof(int));
        foreach (var r in rows)
            table.Rows.Add(Guid.CreateVersion7(), r.Name, r.Sku.ToUpperInvariant(), r.Category, r.Price, r.Stock);

        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand("catalog.usp_ImportProducts", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        var parameter = command.Parameters.Add("@Rows", SqlDbType.Structured);
        parameter.TypeName = "catalog.ProductImportType";
        parameter.Value = table;
        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    // 5) OUTPUT PARAMETER + mapping a SQL error number to a business error.
    public async Task<int> AdjustStockAsync(Guid productId, int delta, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand("catalog.usp_AdjustStock", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add("@Id", SqlDbType.UniqueIdentifier).Value = productId;
        command.Parameters.Add("@Delta", SqlDbType.Int).Value = delta;
        var newStock = command.Parameters.Add("@NewStock", SqlDbType.Int);
        newStock.Direction = ParameterDirection.Output;
        try
        {
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex) when (ex.Number is 50001 or 50002) // our THROW numbers
        {
            throw new DomainException(ex.Message);
        }
        return (int)newStock.Value;
    }

    // 6) SqlBulkCopy inside a transaction: the fastest way to load many rows.
    public async Task<long> SeedPerformanceRowsAsync(int count, CancellationToken ct)
    {
        var table = new DataTable();
        table.Columns.Add("Sku", typeof(string));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Category", typeof(string));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("CreatedAt", typeof(DateTime));
        for (var i = 0; i < Math.Clamp(count, 1, 200_000); i++)
            table.Rows.Add($"BULK-{Guid.NewGuid():N}", $"Bulk item {i}", $"Cat{i % 20}", i % 5000, DateTime.UtcNow);

        var watch = Stopwatch.StartNew();
        await using var connection = await OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.Default, transaction)
        {
            DestinationTableName = "catalog.ProductsPerf",
            BatchSize = 5_000
        };
        foreach (DataColumn column in table.Columns) bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        await bulk.WriteToServerAsync(table, ct);
        await transaction.CommitAsync(ct);   // disposing without commit would roll back
        return watch.ElapsedMilliseconds;
    }
}
