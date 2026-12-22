using Microsoft.EntityFrameworkCore;
using NovaMart.Contracts.Grpc;
using NovaMart.Ordering.Api.Data;
using NovaMart.Ordering.Api.Messaging;
using NovaMart.Ordering.Api.Services;
using NovaMart.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddControllers();

builder.Services.AddDbContext<OrderingDbContext>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("NovaMart"),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")));

// gRPC CLIENT registered through HttpClientFactory, which manages connections for us.
builder.Services.AddGrpcClient<Stock.StockClient>(o =>
    o.Address = new Uri(builder.Configuration["Services:CatalogGrpc"]!));

builder.Services.AddScoped<OrderService>();
builder.Services.AddSingleton<RabbitPublisher>();
builder.Services.AddSingleton<KafkaPublisher>();
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();
app.UseServiceDefaults();
app.MapControllers();
app.Run();
