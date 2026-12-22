namespace NovaMart.Contracts;

// INTEGRATION EVENTS: facts one service announces to other services. Keep them small and stable.
public sealed record OrderPlaced(Guid OrderId, Guid UserId, string Email, decimal Total, DateTime OccurredAtUtc);
public sealed record OrderCancelled(Guid OrderId, Guid UserId, string Email, decimal Total, DateTime OccurredAtUtc);

public static class Topics
{
    public const string Exchange = "novamart.events";      // RabbitMQ topic exchange
    public const string OrderPlaced = "order.placed";      // RabbitMQ routing keys
    public const string OrderCancelled = "order.cancelled";
    public const string KafkaOrders = "novamart.orders";   // Kafka topic
}
