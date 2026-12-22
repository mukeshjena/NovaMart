using Microsoft.Extensions.DependencyInjection;
using NovaMart.Catalog.Application.Behaviors;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Application;

public static class DependencyInjection
{
    // LIFETIMES: Transient = new every time, Scoped = one per HTTP request, Singleton = one per app.
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher>();

        // OPEN GENERICS. Order matters: the first registered behaviour is the outermost.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CachingBehavior<,>));

        // REFLECTION + LINQ: find every handler and validator, so new ones need no extra line here.
        Type[] contracts = [typeof(IRequestHandler<,>), typeof(IValidator<>)];

        var registrations =
            from type in typeof(DependencyInjection).Assembly.GetTypes()
            where type is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contracts.Contains(contract.GetGenericTypeDefinition())
            select (contract, type);

        foreach (var (contract, type) in registrations)
            services.AddScoped(contract, type);

        return services; // returning the collection allows method chaining
    }
}
