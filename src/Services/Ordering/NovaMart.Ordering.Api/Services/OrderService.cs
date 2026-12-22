using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NovaMart.Contracts;
using NovaMart.Contracts.Grpc;
using NovaMart.Ordering.Api.Data;
using NovaMart.SharedKernel;

namespace NovaMart.Ordering.Api.Services;

public sealed record OrderLine(Guid ProductId, int Quantity);

// SAGA (orchestration): several local steps across services, each with a COMPENSATING action.
// There is no distributed transaction between Catalog and Ordering.
public sealed class OrderService(OrderingDbContext db, Stock.StockClient stock, ILogger<OrderService> logger)
{
    public async Task<Order> PlaceAsync(Guid userId, string email, IReadOnlyList<OrderLine> lines, CancellationToken ct)
    {
        if (lines.Count == 0 || lines.Any(l => l.Quantity <= 0))
            throw new BusinessRuleException("An order needs at least one line with a positive quantity.");

        var order = new Order { UserId = userId, Email = email };
        var reserved = new Stack<OrderLine>(); // STACK: undo in reverse order (last in, first out)

        try
        {
            foreach (var line in lines)
            {
                var reply = await stock.ReserveAsync(
                    new StockRequest { ProductId = line.ProductId.ToString(), Quantity = line.Quantity },
                    deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct); // never wait for ever

                if (!reply.Success) throw new BusinessRuleException(reply.Error);
                reserved.Push(line);

                order.Items.Add(new OrderItem
                {
                    ProductId = line.ProductId,
                    ProductName = reply.Name,
                    UnitPrice = decimal.Parse(reply.UnitPrice, CultureInfo.InvariantCulture), // the server decides the price
                    Quantity = line.Quantity
                });
            }

            order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);
            db.Orders.Add(order);
            AddToOutbox(new OrderPlaced(order.Id, userId, email, order.Total, DateTime.UtcNow));

            await db.SaveChangesAsync(ct); // ATOMIC: order + items + outbox message, or nothing
            return order;
        }
        catch
        {
            while (reserved.TryPop(out var line)) await ReleaseAsync(line); // compensate
            throw;                                                          // "throw;" keeps the stack trace
        }
    }

    public async Task<bool> CancelAsync(Guid orderId, Guid userId, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct);
        if (order is null) return false;
        if (order.Status == OrderStatus.Cancelled) return true; // idempotent

        order.Status = OrderStatus.Cancelled;
        AddToOutbox(new OrderCancelled(order.Id, userId, order.Email, order.Total, DateTime.UtcNow));
        try
        {
            await db.SaveChangesAsync(ct); // RowVersion stops two cancels from both releasing stock
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("The order was changed by someone else.");
        }

        foreach (var item in order.Items) await ReleaseAsync(new OrderLine(item.ProductId, item.Quantity));
        return true;
    }

    private void AddToOutbox<T>(T message) where T : class // GENERIC METHOD with a constraint
    {
        var type = message is OrderPlaced ? Topics.OrderPlaced : Topics.OrderCancelled;
        db.Outbox.Add(new OutboxMessage { Type = type, Payload = JsonSerializer.Serialize(message) });
    }

    private async Task ReleaseAsync(OrderLine line)
    {
        try
        {
            await stock.ReleaseAsync(new StockRequest { ProductId = line.ProductId.ToString(), Quantity = line.Quantity },
                deadline: DateTime.UtcNow.AddSeconds(5));
        }
        catch (Exception ex)
        {
            // A real system would retry this from a queue.
            logger.LogError(ex, "Could not release stock for {ProductId}", line.ProductId);
        }
    }
}
