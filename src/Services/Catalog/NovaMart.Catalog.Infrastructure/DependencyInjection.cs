using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NovaMart.Catalog.Application.Reports;
using NovaMart.Catalog.Domain.Products;
using NovaMart.Catalog.Infrastructure.Persistence;
using NovaMart.Catalog.Infrastructure.Reports;

namespace NovaMart.Catalog.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var mode = config["Catalog:Persistence"] ?? "InMemory";
        var connectionString = config.GetConnectionString("NovaMart") ?? "";

        // STRATEGY chosen by configuration: change one setting, not the code.
        switch (mode)
        {
            case "EfCore":
                services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(connectionString, sql =>
                {
                    sql.MigrationsHistoryTable("__EFMigrationsHistory", "catalog"); // one history per service
                    sql.EnableRetryOnFailure();                                     // transient fault handling
                }));
                services.AddScoped<IProductRepository, EfProductRepository>();
                break;
            case "AdoNet":
                services.AddScoped<IProductRepository>(_ => new AdoNetProductRepository(connectionString));
                break;
            default:
                services.AddSingleton<IProductRepository, InMemoryProductRepository>();
                break;
        }

        services.AddScoped<ICatalogReports>(_ => new AdoNetCatalogReports(connectionString)); // factory lambda
        return services;
    }
}
