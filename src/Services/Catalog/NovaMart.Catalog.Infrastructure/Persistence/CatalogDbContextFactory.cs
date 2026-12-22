using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// Used only by the "dotnet ef" tool, so migrations do not need the API to be running.
public sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__NovaMart")
            ?? throw new InvalidOperationException("Set ConnectionStrings__NovaMart before running dotnet ef.");

        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "catalog"))
            .Options;

        return new CatalogDbContext(options);
    }
}
