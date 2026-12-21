using NovaMart.Catalog.Api.Filters;
using NovaMart.Catalog.Api.Middleware;
using NovaMart.Catalog.Application;
using NovaMart.Catalog.Infrastructure;

var builder = WebApplication.CreateBuilder(args); // loads config, logging and the DI container

// 1) REGISTER services
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ActionTimingFilter>();        // global action filter
    options.Filters.Add<ConcurrencyExceptionFilter>(); // global exception filter
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddCatalogApplication();
builder.Services.AddCatalogInfrastructure(builder.Configuration);

var app = builder.Build();

// 2) BUILD the request pipeline. ORDER MATTERS: requests go top to bottom, responses bottom to top.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();               // JSON document at /openapi/v1.json

app.MapControllers();
app.MapHealthChecks("/health");     // used later by Docker, Kubernetes and the load balancer

app.Run();