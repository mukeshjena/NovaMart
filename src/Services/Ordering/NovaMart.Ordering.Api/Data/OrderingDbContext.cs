using Microsoft.EntityFrameworkCore;

namespace NovaMart.Ordering.Api.Data;

public enum OrderStatus { Placed, Cancelled }

public sealed class Order
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }                 // no foreign key into [identity]: another service's data
    public required string Email { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;
    public decimal Total { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public List<OrderItem> Items { get; set; } = []; // ONE-TO-MANY
}

public sealed class OrderItem
{
    public long Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public required string ProductName { get; set; } // copied on purpose (denormalisation):
    public decimal UnitPrice { get; set; }           // an old order keeps the price paid
    public int Quantity { get; set; }
}

// OUTBOX: the event is saved in the SAME transaction as the order, then published later.
public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
}

public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("ordering");

        model.Entity<Order>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20); // enum stored as text
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.CreatedAtUtc }).IsDescending(false, true);
        });

        model.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems");
            e.Property(x => x.ProductName).HasMaxLength(200);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
        });

        model.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasMaxLength(100);
            // FILTERED INDEX: only unprocessed rows are indexed, so it stays tiny.
            e.HasIndex(x => x.OccurredAtUtc).HasFilter("[ProcessedAtUtc] IS NULL");
        });
    }
}
