using Microsoft.EntityFrameworkCore;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// DbContext = Unit of Work (tracks changes, saves them in one transaction). DbSet = repository of rows.
public sealed partial class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<ProductRow> Products => Set<ProductRow>();

    // PARTIAL METHOD: another file of this class may add more mapping (used by migration 2).
    partial void ConfigureRelations(ModelBuilder modelBuilder);

    // FLUENT API: mapping rules live here instead of attributes on the classes.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("catalog");   // tables become catalog.TableName

        modelBuilder.Entity<ProductRow>(entity =>
        {
            entity.ToTable("Products", table =>
            {
                // Tell EF about the trigger, otherwise saving fails on a table that has one.
                table.HasTrigger("trg_Products_StockAudit");
                table.HasCheckConstraint("CK_Products_Price", "[Price] >= 0");
                table.HasCheckConstraint("CK_Products_Stock", "[Stock] >= 0");
            });
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();          // the domain creates the id
            entity.Property(p => p.Name).HasMaxLength(200);
            entity.Property(p => p.Sku).HasMaxLength(50);
            entity.Property(p => p.Category).HasMaxLength(100);
            entity.Property(p => p.Price).HasPrecision(18, 2);
            entity.Property(p => p.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);
            entity.Property(p => p.ProductType).HasMaxLength(20);
            entity.Property(p => p.RowVersion).IsRowVersion();          // concurrency token
            entity.HasIndex(p => p.Sku).IsUnique().HasFilter("[IsDeleted] = 0"); // filtered unique index
            entity.HasQueryFilter(p => !p.IsDeleted);                   // applied to every LINQ query
        });

        ConfigureRelations(modelBuilder);
    }
}
