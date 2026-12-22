using Microsoft.EntityFrameworkCore;

namespace NovaMart.Catalog.Infrastructure.Persistence;

// NORMALISATION: each category name is now stored once, and products point to it.
public sealed class CategoryRow
{
    public string Name { get; set; } = "";      // natural primary key
}

public sealed partial class CatalogDbContext // PARTIAL CLASS: the same class, second file
{
    public DbSet<CategoryRow> Categories => Set<CategoryRow>();

    partial void ConfigureRelations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CategoryRow>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(c => c.Name);
            entity.Property(c => c.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<ProductRow>()
            .HasOne<CategoryRow>().WithMany()           // ONE category has MANY products
            .HasForeignKey(p => p.Category)
            .OnDelete(DeleteBehavior.Restrict);         // cannot delete a category that is in use
    }
}
