using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Caching.Distributed;
using NovaMart.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NovaMart.Notification.Worker;

// RABBITMQ CONSUMER + PRODUCER/CONSUMER PATTERN with an in-memory Channel<T>.
public sealed class RabbitConsumer(
    IConfiguration config, IServiceScopeFactory scopes, IDistributedCache cache,
    OrderStats stats, ILogger<RabbitConsumer> logger) : BackgroundService
{
    private const string Queue = "notifications.orders";
    private const string DeadLetter = "notifications.orders.dead";

    private sealed record Envelope(ulong DeliveryTag, string MessageId, string Body);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { Uri = new Uri(config.GetConnectionString("RabbitMq")!) };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(Topics.Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);

        // DEAD LETTER QUEUE: messages that fail are parked here instead of looping for ever.
        await channel.QueueDeclareAsync(DeadLetter, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = DeadLetter
            }, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(Queue, Topics.Exchange, "order.*", cancellationToken: stoppingToken);

        // PREFETCH: the broker sends at most 10 unacknowledged messages (back-pressure).
        await channel.BasicQosAsync(0, 10, false, stoppingToken);

        var work = System.Threading.Channels.Channel.CreateBounded<Envelope>(20);
        using var channelLock = new SemaphoreSlim(1, 1); // a RabbitMQ channel is used by one thread at a time

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, e) => // EVENT + async lambda
            await work.Writer.WriteAsync(new Envelope(e.DeliveryTag,
                e.BasicProperties.MessageId ?? Guid.NewGuid().ToString(),
                Encoding.UTF8.GetString(e.Body.Span)), stoppingToken);

        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);

        // MULTITHREADING: three workers read from the same in-memory channel.
        var workers = Enumerable.Range(1, 3).Select(async number =>
        {
            await foreach (var message in work.Reader.ReadAllAsync(stoppingToken))
            {
                var ok = await TryHandleAsync(number, message, stoppingToken);

                await channelLock.WaitAsync(stoppingToken);
                try
                {
                    if (ok) await channel.BasicAckAsync(message.DeliveryTag, false, stoppingToken);
                    else await channel.BasicNackAsync(message.DeliveryTag, false, requeue: false, stoppingToken);
                }
                finally { channelLock.Release(); }
            }
        });

        await Task.WhenAll(workers);
    }

    private async Task<bool> TryHandleAsync(int worker, Envelope message, CancellationToken ct)
    {
        try
        {
            // IDEMPOTENT CONSUMER: the same message id is acted on only once.
            var key = $"processed:{message.MessageId}";
            if (await cache.GetStringAsync(key, ct) is not null) return true;

            using var json = JsonDocument.Parse(message.Body);
            var email = json.RootElement.GetProperty("Email").GetString();
            logger.LogInformation("Worker {Worker}: e-mail to {Email} (simulated)", worker, email);

            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<WebhookSender>().SendAsync(message.Body, ct);

            await cache.SetStringAsync(key, "1",
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1) }, ct);
            stats.Count();
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Message {Id} failed, sending to the dead letter queue", message.MessageId);
            return false;
        }
    }
}
