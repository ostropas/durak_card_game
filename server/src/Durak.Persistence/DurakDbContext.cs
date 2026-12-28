using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class DurakDbContext(DbContextOptions<DurakDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();

    public DbSet<Match> Matches => Set<Match>();

    public DbSet<MatchParticipant> MatchParticipants => Set<MatchParticipant>();

    public DbSet<LoggedCommand> MatchCommands => Set<LoggedCommand>();

    public DbSet<RewardGrant> RewardGrants => Set<RewardGrant>();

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
        modelBuilder.Entity<Match>().HasMany(match => match.Participants).WithOne().HasForeignKey(participant => participant.MatchId);
        modelBuilder.Entity<MatchParticipant>(participant =>
        {
            participant.HasKey(row => new { row.MatchId, row.Seat });
            participant.HasOne<Player>().WithMany().HasForeignKey(row => row.PlayerId);
            participant.Property(row => row.Outcome).HasConversion<string>();
        });
        modelBuilder.Entity<LoggedCommand>(command =>
        {
            command.HasKey(row => new { row.MatchId, row.Seq });
            command.HasOne<Match>().WithMany().HasForeignKey(row => row.MatchId);
            command.Property(row => row.Command).HasConversion(value => CommandText.Write(value), text => CommandText.Read(text));
        });
        modelBuilder.Entity<RewardGrant>(grant =>
        {
            grant.HasKey(row => new { row.SourceType, row.SourceId, row.PlayerId });
            grant.HasOne<Player>().WithMany().HasForeignKey(row => row.PlayerId);
            grant.Property(row => row.SourceType).HasConversion<string>();
        });
    }
}
