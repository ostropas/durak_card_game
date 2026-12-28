using System.Security.Cryptography;
using Durak.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Durak.Persistence;

public sealed class PlayerStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time)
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
        catch (DbUpdateException exception) when (IsAlreadyCreated(exception))
        {
            return await FindProfileAsync(player, cancellationToken) ?? throw new InvalidOperationException($"Player {player.Value} cannot be created.", exception);
        }
    }

    private static bool IsAlreadyCreated(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }

    public async Task<PlayerProfile?> FindProfileAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await database.Players
            .Where(row => row.Id == player.Value)
            .Select(row => new PlayerProfile(row.Nickname, row.Wallet.Coins, row.Stats.Rating, row.Version))
            .SingleOrDefaultAsync(cancellationToken);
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
        return new PlayerProfile(row.Nickname, row.Wallet.Coins, row.Stats.Rating, row.Version);
    }
}
