using System.Security.Cryptography;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class PlayerStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time) : IPlayerProfiles
{
    private const long StartingCoins = 1000;
    private const int StartingRating = 1000;

    public async Task<PlayerProfile> SignInAsync(PlayerId player, string firebaseUid, CancellationToken cancellationToken)
    {
        if (await FindProfileAsync(player, cancellationToken) is { } known)
        {
            return known;
        }

        try
        {
            return await CreateAsync(player, firebaseUid, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return await FindProfileAsync(player, cancellationToken) ?? throw new InvalidOperationException($"Player {player.Value} cannot be created.", exception);
        }
    }

    public async Task<PlayerProfile?> FindProfileAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Players
            .Where(row => row.Id == player.Value)
            .Select(row => new PlayerProfile(row.Nickname, row.Wallet.Coins, row.Stats.Rating, row.Version, row.Avatar, row.Wallet.Crystals, row.CardBack, row.Felt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsNewcomerAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return !await database.MatchParticipants.AnyAsync(row => row.PlayerId == player.Value && row.Outcome != null, cancellationToken);
    }

    public async Task<PlayerProfile?> ChangeAsync(PlayerId player, PublicProfile chosen, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chosen);

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!(await database.LockPlayersAsync([player.Value], cancellationToken)).TryGetValue(player.Value, out var row))
        {
            return null;
        }

        row.Version++;
        row.Nickname = chosen.Nickname;
        row.Avatar = chosen.Avatar;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row.ToProfile();
    }

    private async Task<PlayerProfile> CreateAsync(PlayerId player, string firebaseUid, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var row = new Player
        {
            Id = player.Value,
            FirebaseUid = firebaseUid,
            Nickname = $"Guest {RandomNumberGenerator.GetInt32(1000, 10_000)}",
            CreatedAt = time.GetUtcNow(),
            Wallet = new Wallet { Coins = StartingCoins },
            Stats = new PlayerStats { Rating = StartingRating },
        };
        database.Players.Add(row);
        await database.SaveChangesAsync(cancellationToken);
        return row.ToProfile();
    }
}
