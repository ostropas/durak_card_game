using Durak.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class DurakDbContext(DbContextOptions<DurakDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();

    public DbSet<Table> Tables => Set<Table>();

    public DbSet<ScheduledEvent> Events => Set<ScheduledEvent>();

    public DbSet<Match> Matches => Set<Match>();

    public DbSet<MatchParticipant> MatchParticipants => Set<MatchParticipant>();

    public DbSet<LoggedCommand> MatchCommands => Set<LoggedCommand>();

    public DbSet<RewardGrant> RewardGrants => Set<RewardGrant>();

    internal IQueryable<ScheduledEvent> EventsRunningAt(DateTimeOffset moment)
    {
        return Events.Where(row => row.StartsAt <= moment && row.EndsAt > moment);
    }

    internal async Task<Dictionary<Guid, Player>> LockPlayersAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        // A statement of its own: one that waits for a lock still reads the joined rows as they were before the wait.
        // Not FOR UPDATE: the foreign key check of the players' next match would wait for it, or deadlock with it.
        await Database.ExecuteSqlAsync($"SELECT 1 FROM players WHERE id = ANY ({ids}) ORDER BY id FOR NO KEY UPDATE", cancellationToken);
        return await Players
            .Include(player => player.Wallet)
            .Include(player => player.Stats)
            .Where(player => ids.Contains(player.Id))
            .ToDictionaryAsync(player => player.Id, cancellationToken);
    }

    internal void Grant(Player player, GrantSource source, string sourceId, long coins, DateTimeOffset grantedAt)
    {
        if (coins == 0)
        {
            return;
        }

        player.Wallet.Coins += coins;
        RewardGrants.Add(new RewardGrant { SourceType = source, SourceId = sourceId, PlayerId = player.Id, Coins = coins, GrantedAt = grantedAt });
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Player>(player =>
        {
            player.HasIndex(row => row.FirebaseUid).IsUnique();
            player.Property(row => row.Avatar).HasConversion<string>().HasDefaultValue(AvatarId.Gentleman);
            player.HasOne(row => row.Wallet).WithOne().HasForeignKey<Wallet>(wallet => wallet.PlayerId);
            player.HasOne(row => row.Stats).WithOne().HasForeignKey<PlayerStats>(stats => stats.PlayerId);
        });
        modelBuilder.Entity<Wallet>().ToTable("wallets").HasKey(wallet => wallet.PlayerId);
        modelBuilder.Entity<PlayerStats>().ToTable("player_stats").HasKey(stats => stats.PlayerId);
        modelBuilder.Entity<Table>(table =>
        {
            table.Property(row => row.Id).ValueGeneratedNever();
            table.Property(row => row.EventOnly).HasDefaultValue(false);
            table.ToTable(rows =>
            {
                rows.HasCheckConstraint("ck_tables_stake", "entry >= 0 AND prize > entry AND (entry = 0 OR prize < 2 * entry)");
                rows.HasCheckConstraint("ck_tables_turn_seconds", "turn_seconds > 0");
                rows.HasCheckConstraint("ck_tables_window", "opens_at < closes_at");
            });
        });
        modelBuilder.Entity<ScheduledEvent>(scheduled =>
        {
            scheduled.Property(row => row.Theme).HasConversion<string>();
            scheduled.HasOne<Table>().WithMany().HasForeignKey(row => row.TableId).OnDelete(DeleteBehavior.Restrict);
            scheduled.ToTable(rows =>
            {
                rows.HasCheckConstraint("ck_events_period", "starts_at < ends_at");
                rows.HasCheckConstraint("ck_events_theme", $"theme IN ({string.Join(", ", Enum.GetNames<EventTheme>().Select(name => $"'{name}'"))})");
            });
        });
        modelBuilder.Entity<Match>(match =>
        {
            match.HasMany(row => row.Participants).WithOne().HasForeignKey(participant => participant.MatchId);
            match.HasOne(row => row.Table).WithMany().HasForeignKey(row => row.TableId).OnDelete(DeleteBehavior.Restrict);
            match.HasOne<ScheduledEvent>().WithMany().HasForeignKey(row => row.EventId).OnDelete(DeleteBehavior.Restrict);
        });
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
        });
        modelBuilder.Entity<RewardGrant>(grant =>
        {
            grant.HasKey(row => new { row.SourceType, row.SourceId, row.PlayerId });
            grant.HasOne<Player>().WithMany().HasForeignKey(row => row.PlayerId);
            grant.Property(row => row.SourceType).HasConversion<string>();
        });
    }
}
