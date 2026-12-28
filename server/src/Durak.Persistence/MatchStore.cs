using Durak.Domain;
using Durak.Matches;
using Microsoft.EntityFrameworkCore;

namespace Durak.Persistence;

public sealed class MatchStore(IDbContextFactory<DurakDbContext> databases)
{
    private const long Prize = 50;
    private const int BotRating = 1000;

    public async Task<IReadOnlyList<MatchReward>> RecordAsync(MatchResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        await using var database = await databases.CreateDbContextAsync();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var players = await LockPlayersAsync(database, result);
        var match = await database.Matches.Include(row => row.Participants).SingleAsync(row => row.Id == result.MatchId);
        if (match.EndedAt is null)
        {
            Apply(database, match, result, players);
            await database.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return await ReadRewardsAsync(database, result.MatchId);
    }

    private static async Task<Dictionary<Guid, Player>> LockPlayersAsync(DurakDbContext database, MatchResult result)
    {
        Guid[] ids = [.. result.Seats.Select(seat => seat.Player).OfType<PlayerId>().Select(player => player.Value)];

        // A statement of its own: one that waits for a lock still reads the joined rows as they were before the wait.
        // Not FOR UPDATE: the foreign key check of the players' next match would wait for it, or deadlock with it.
        await database.Database.ExecuteSqlAsync($"SELECT 1 FROM players WHERE id = ANY ({ids}) ORDER BY id FOR NO KEY UPDATE");
        return await database.Players
            .Include(player => player.Wallet)
            .Include(player => player.Stats)
            .Where(player => ids.Contains(player.Id))
            .ToDictionaryAsync(player => player.Id);
    }

    private static void Apply(DurakDbContext database, Match match, MatchResult result, Dictionary<Guid, Player> players)
    {
        match.EndedAt = result.EndedAt;
        int[] ratings = [.. result.Seats.Select(seat => seat.Player is { } player ? players[player.Value].Stats.Rating : BotRating)];
        for (var seat = 0; seat < result.Seats.Count; seat++)
        {
            var (id, outcome) = result.Seats[seat];
            var change = Elo.Change(ratings[seat], ratings[1 - seat], ScoreOf(outcome));
            var participant = match.Participants.Single(row => row.Seat == seat);
            participant.Outcome = outcome;
            participant.RatingDelta = change;
            if (id is not { } playerId)
            {
                continue;
            }

            var player = players[playerId.Value];
            player.Version++;
            player.Stats.Rating += change;
            if (outcome == SeatOutcome.Won)
            {
                player.Wallet.Coins += Prize;
                database.RewardGrants.Add(new RewardGrant
                {
                    SourceType = GrantSource.Match,
                    SourceId = result.MatchId.ToString(),
                    PlayerId = player.Id,
                    Coins = Prize,
                    GrantedAt = result.EndedAt,
                });
            }
        }
    }

    private static double ScoreOf(SeatOutcome outcome)
    {
        return outcome switch
        {
            SeatOutcome.Won => Elo.Win,
            SeatOutcome.Drawn => Elo.Draw,
            SeatOutcome.Lost => Elo.Loss,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
        };
    }

    private static async Task<IReadOnlyList<MatchReward>> ReadRewardsAsync(DurakDbContext database, Guid matchId)
    {
        var source = matchId.ToString();
        return await database.MatchParticipants
            .Where(participant => participant.MatchId == matchId && participant.RatingDelta != null)
            .Join(database.Players, participant => participant.PlayerId, player => player.Id, (participant, player) => new MatchReward(
                new PlayerId(player.Id),
                participant.RatingDelta!.Value,
                database.RewardGrants
                    .Where(grant => grant.SourceType == GrantSource.Match && grant.SourceId == source && grant.PlayerId == player.Id)
                    .Sum(grant => grant.Coins),
                new PlayerProfile(player.Nickname, player.Wallet.Coins, player.Stats.Rating, player.Version)))
            .ToListAsync();
    }
}
