using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using NovaMart.Contracts;

namespace NovaMart.Notification.Worker;

// CONSUMER GROUP: instances with the same GroupId share the partitions between them.
public sealed class KafkaAnalyticsConsumer(IConfiguration config, OrderStats stats, ILogger<KafkaAnalyticsConsumer> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Run(() => Consume(stoppingToken), stoppingToken); // Consume() blocks, so use its own thread

    private void Consume(CancellationToken ct)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"],
            GroupId = "order-analytics",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            AllowAutoCreateTopics = true
        }).Build();
        consumer.Subscribe(Topics.KafkaOrders);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = consumer.Consume(ct);
                var type = result.Message.Headers.TryGetLastBytes("type", out var bytes)
                    ? Encoding.UTF8.GetString(bytes) : "unknown";
                using var json = JsonDocument.Parse(result.Message.Value);
                var total = stats.Add(type, json.RootElement.GetProperty("Total").GetDecimal());

                logger.LogInformation("Analytics {Type}: total {Total}, partition {Partition}, offset {Offset}",
                    type, total, result.Partition.Value, result.Offset.Value);
                consumer.Commit(result); // OFFSET = how far this group has read
            }
            catch (OperationCanceledException) { break; }
            catch (ConsumeException ex)
            {
                logger.LogWarning("Kafka: {Reason}", ex.Error.Reason);
                Thread.Sleep(2000);
            }
        }
        consumer.Close();
    }
}
