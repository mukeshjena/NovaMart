using Microsoft.EntityFrameworkCore;

namespace NovaMart.Identity.Api.Data;

public sealed class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Email { get; set; }          // "required": must be set when creating
    public string PasswordHash { get; set; } = "";      // never store the password itself
    public int FailedLogins { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public List<Role> Roles { get; set; } = [];          // MANY-TO-MANY
}

public sealed class Role
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public List<User> Users { get; set; } = [];
}

// One row per issued refresh token. Rows with the same SessionId form one login on one device.
public sealed class RefreshToken
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid SessionId { get; set; }
    public required string TokenHash { get; set; }       // only the HASH is stored
    public string Device { get; set; } = "";
    public string IpAddress { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("identity");

        model.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasMany(x => x.Roles).WithMany(x => x.Users)
                .UsingEntity(join => join.ToTable("UserRoles"));   // the junction table
        });

        model.Entity<Role>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(50);
            e.HasData(new Role { Id = 1, Name = "Admin" }, new Role { Id = 2, Name = "Customer" }); // seed data
        });

        model.Entity<RefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.Device).HasMaxLength(300);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.RevokedAtUtc });    // composite index for "my sessions"
        });
    }
}
