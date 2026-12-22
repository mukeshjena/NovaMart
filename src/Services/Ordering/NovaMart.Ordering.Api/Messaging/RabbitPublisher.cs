using System.Text;
using NovaMart.Contracts;
using RabbitMQ.Client;

namespace NovaMart.Ordering.Api.Messaging;

// SINGLETON: one connection and channel for the whole application (creating them is expensive).
public sealed class RabbitPublisher(IConfiguration config) : IAsyncDisposable
{
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(string routingKey, Guid messageId, string json, CancellationToken ct)
    {
        var channel = await ChannelAsync(ct);
        var properties = new BasicProperties { Persistent = true, MessageId = messageId.ToString() };

        // With publisher confirmations on, this await finishes only when the broker has the message.
        await channel.BasicPublishAsync(Topics.Exchange, routingKey, mandatory: false,
            basicProperties: properties, body: Encoding.UTF8.GetBytes(json), cancellationToken: ct);
    }

    // Called only from the single outbox loop, so no lock is needed here.
    private async Task<IChannel> ChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true }) return _channel;

        var factory = new ConnectionFactory { Uri = new Uri(config.GetConnectionString("RabbitMq")!) };
        _connection = await factory.CreateConnectionAsync(ct);
        _channel = await _connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);

        // TOPIC EXCHANGE: queues choose what they want with patterns such as "order.*".
        await _channel.ExchangeDeclareAsync(Topics.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
        return _channel;
    }

    public async ValueTask DisposeAsync() // release unmanaged resources (network connections)
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
