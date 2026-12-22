using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NovaMart.Ordering.Api.Data;

namespace NovaMart.Ordering.Api.Messaging;

// BACKGROUND SERVICE: runs beside the web requests for the life of the application.
// OUTBOX delivery is "at least once": a crash after publishing means a resend, so consumers must be idempotent.
// Run one instance of this publisher; several would need row locking (UPDLOCK, READPAST).
public sealed class OutboxPublisher(
    IServiceScopeFactory scopes, RabbitPublisher rabbit, KafkaPublisher kafka, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PublishBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox loop failed; will try again");
            }
        }
    }

    private async Task PublishBatchAsync(CancellationToken ct)
    {
        // A singleton cannot use a scoped DbContext directly, so it creates a scope.
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();

        var batch = await db.Outbox.Where(m => m.ProcessedAtUtc == null && m.Attempts < 10)
            .OrderBy(m => m.OccurredAtUtc).Take(20).ToListAsync(ct);

        foreach (var message in batch)
        {
            try
            {
                await rabbit.PublishAsync(message.Type, message.Id, message.Payload, ct); // task queue
                var orderId = JsonDocument.Parse(message.Payload).RootElement.GetProperty("OrderId").GetString()!;
                await kafka.PublishAsync(orderId, message.Type, message.Payload, ct);     // event stream
                message.ProcessedAtUtc = DateTime.UtcNow;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.Attempts++;
                message.Error = ex.Message;
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
