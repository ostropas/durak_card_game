using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class DurakDbContext(DbContextOptions<DurakDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Player>(player =>
        {
            player.HasIndex(row => row.FirebaseUid).IsUnique();
            player.HasOne(row => row.Wallet).WithOne().HasForeignKey<Wallet>(wallet => wallet.PlayerId);
            player.HasOne(row => row.Stats).WithOne().HasForeignKey<PlayerStats>(stats => stats.PlayerId);
        });
        modelBuilder.Entity<Wallet>().ToTable("wallets").HasKey(wallet => wallet.PlayerId);
        modelBuilder.Entity<PlayerStats>().ToTable("player_stats").HasKey(stats => stats.PlayerId);
    }
}
