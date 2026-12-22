using Confluent.Kafka;
using NovaMart.Contracts;

namespace NovaMart.Ordering.Api.Messaging;

// KAFKA: an append-only LOG. Messages stay after being read, and many consumer groups can replay them.
public sealed class KafkaPublisher(IConfiguration config) : IDisposable
{
    private readonly IProducer<string, string> _producer = new ProducerBuilder<string, string>(new ProducerConfig
    {
        BootstrapServers = config["Kafka:BootstrapServers"],
        Acks = Acks.All,             // wait for all in-sync replicas
        EnableIdempotence = true     // producer retries do not create duplicates
    }).Build();

    // The KEY picks the partition, so all events of one order keep their order.
    public Task PublishAsync(string key, string type, string json, CancellationToken ct) =>
        _producer.ProduceAsync(Topics.KafkaOrders, new Message<string, string>
        {
            Key = key,
            Value = json,
            Headers = new Headers { { "type", System.Text.Encoding.UTF8.GetBytes(type) } }
        }, ct);

    public void Dispose() => _producer.Dispose();
}
