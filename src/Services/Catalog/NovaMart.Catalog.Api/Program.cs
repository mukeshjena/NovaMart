using NovaMart.Catalog.Api.Filters;
using NovaMart.Catalog.Api.GraphQL;
using NovaMart.Catalog.Api.GrpcServices;
using NovaMart.Catalog.Api.Hubs;
using NovaMart.Catalog.Application;
using NovaMart.Catalog.Infrastructure;
using NovaMart.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();                          // cache, JWT, health checks

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ActionTimingFilter>();         // global action filter
    options.Filters.Add<ConcurrencyExceptionFilter>(); // global exception filter
});
builder.Services.AddOpenApi();
builder.Services.AddGrpc();                            // gRPC server
builder.Services.AddGraphQLServer().AddQueryType<Query>();

// BACKPLANE: with several instances, Redis forwards SignalR messages to all of them.
var signalR = builder.Services.AddSignalR();
if (builder.Configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
    signalR.AddStackExchangeRedis(redis);
builder.Services.AddCatalogApplication();
builder.Services.AddCatalogInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseServiceDefaults();                              // correlation id, errors, authn, authz, /health

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapControllers();
app.MapGrpcService<StockGrpcService>();
app.MapGraphQL();                                      // /graphql (includes a browser IDE)
app.MapHub<StockHub>("/hubs/stock");
app.Run();
