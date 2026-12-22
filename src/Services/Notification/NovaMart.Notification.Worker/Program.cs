using NovaMart.Notification.Worker;

// WORKER SERVICE: a .NET process with no web server. It can also run as a Windows Service.
var builder = Host.CreateApplicationBuilder(args);

var redis = builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrWhiteSpace(redis)) builder.Services.AddDistributedMemoryCache();
else builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redis);

builder.Services.AddSingleton<OrderStats>();
// RESILIENCE (Polly underneath): retries with back-off, a circuit breaker and timeouts.
builder.Services.AddHttpClient<WebhookSender>().AddStandardResilienceHandler();
builder.Services.AddHostedService<RabbitConsumer>();
builder.Services.AddHostedService<KafkaAnalyticsConsumer>();

await builder.Build().RunAsync();
