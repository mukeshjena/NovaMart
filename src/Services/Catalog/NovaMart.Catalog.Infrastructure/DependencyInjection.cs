using Microsoft.Extensions.DependencyInjection;
using NovaMart.Catalog.Domain.Products;
using NovaMart.Catalog.Infrastructure.Persistence;

namespace NovaMart.Catalog.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogInfrastructure(this IServiceCollection services)
    {
        // Singleton, because the data lives inside this object and must survive between requests.
        // A database repository will be Scoped instead.
        services.AddSingleton<IProductRepository, InMemoryProductRepository>();
        return services;
    }
}