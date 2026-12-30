using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class ShopStore(IDbContextFactory<DurakDbContext> databases, TimeProvider time)
{
    public async Task<IReadOnlyList<Offer>> ListOpenAsync(CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        return await OpenOffers(database)
            .OrderBy(offer => offer.Position)
            .ThenBy(offer => offer.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LookId>> ListLooksAsync(PlayerId player, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        var acquired = await database.OwnedLooks
            .Where(row => row.PlayerId == player.Value)
            .Select(row => row.Look)
            .ToListAsync(cancellationToken);
        return [.. OwnedLook.OwnedByEveryone, .. acquired];
    }

    public async Task<PurchaseOutcome> BuyAsync(PlayerId player, string offerId, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var players = await database.LockPlayersAsync([player.Value], cancellationToken);
        var offer = await FindOfferAsync(database, offerId, cancellationToken);
        if (!players.TryGetValue(player.Value, out var buyer) || offer?.Look is not { } look)
        {
            return new PurchaseOutcome.NotOffered();
        }

        // Before the window is checked: a repeat may come after the offer has closed.
        if (await HasAcquiredAsync(database, player, look, cancellationToken))
        {
            return new PurchaseOutcome.Owned(buyer.ToProfile());
        }

        if (!await OpenOffers(database).AnyAsync(row => row.Id == offer.Id, cancellationToken))
        {
            return new PurchaseOutcome.NotOffered();
        }

        var (coins, crystals) = offer.Currency == Currency.Coins ? (offer.Price, 0L) : (0L, offer.Price);
        if (buyer.Wallet.Coins < coins || buyer.Wallet.Crystals < crystals)
        {
            return new PurchaseOutcome.NotCovered();
        }

        var boughtAt = time.GetUtcNow();
        buyer.Version++;
        buyer.Use(look);
        database.Grant(buyer, GrantSource.Purchase, offer.Id, boughtAt, -coins, -crystals);
        database.OwnedLooks.Add(new OwnedLook { PlayerId = player.Value, Look = look, AcquiredAt = boughtAt });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PurchaseOutcome.Owned(buyer.ToProfile());
    }

    public async Task<PlayerProfile?> UseAsync(PlayerId player, LookId look, CancellationToken cancellationToken)
    {
        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        if (!OwnedLook.OwnedByEveryone.Contains(look) && !await HasAcquiredAsync(database, player, look, cancellationToken))
        {
            return null;
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!(await database.LockPlayersAsync([player.Value], cancellationToken)).TryGetValue(player.Value, out var row))
        {
            return null;
        }

        row.Version++;
        row.Use(look);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row.ToProfile();
    }

    public async Task<PlayerProfile?> PayOutAsync(PaymentStore store, VerifiedPayment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);

        await using var database = await databases.CreateDbContextAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var players = await database.LockPlayersAsync([payment.Player.Value], cancellationToken);
        var offer = await FindOfferAsync(database, payment.OfferId, cancellationToken);
        if (!players.TryGetValue(payment.Player.Value, out var payer) || offer?.Crystals is not { } crystals)
        {
            return null;
        }

        var paidAt = time.GetUtcNow();
        if (await TryRecordAsync(database, store, payment, paidAt, cancellationToken))
        {
            payer.Version++;
            database.Grant(payer, GrantSource.Payment, $"{store}/{payment.TransactionId}", paidAt, crystals: crystals);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return payer.ToProfile();
    }

    private IQueryable<Offer> OpenOffers(DurakDbContext database)
    {
        var now = time.GetUtcNow();
        return database.Offers
            .AsNoTracking()
            .Where(offer => (offer.OpensAt == null || offer.OpensAt <= now) && (offer.ClosesAt == null || offer.ClosesAt > now));
    }

    private static async Task<Offer?> FindOfferAsync(DurakDbContext database, string? id, CancellationToken cancellationToken)
    {
        // The id comes from a client, and PostgreSQL answers a zero character with an error.
        if (id is null || id.Contains('\0', StringComparison.Ordinal))
        {
            return null;
        }

        return await database.Offers.AsNoTracking().SingleOrDefaultAsync(offer => offer.Id == id, cancellationToken);
    }

    private static Task<bool> HasAcquiredAsync(DurakDbContext database, PlayerId player, LookId look, CancellationToken cancellationToken)
    {
        return database.OwnedLooks.AnyAsync(row => row.PlayerId == player.Value && row.Look == look, cancellationToken);
    }

    private static async Task<bool> TryRecordAsync(DurakDbContext database, PaymentStore store, VerifiedPayment payment, DateTimeOffset paidAt, CancellationToken cancellationToken)
    {
        // The lock on the player does not hold back a proof with the same transaction for another player; the key of the table does.
        return await database.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO payments (store, transaction_id, player_id, offer_id, paid_at)
            VALUES ({store.ToString()}, {payment.TransactionId}, {payment.Player.Value}, {payment.OfferId}, {paidAt})
            ON CONFLICT DO NOTHING
            """,
            cancellationToken) == 1;
    }
}
