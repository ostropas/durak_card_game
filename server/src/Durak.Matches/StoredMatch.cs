using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches;

public sealed record StoredMatch(MatchHeader Header, int RulesVersion, int StateVersion, IReadOnlyList<StoredMove> Moves, IReadOnlyDictionary<PlayerId, PublicProfile> Profiles, bool IsSuperseded)
{
    public DurakGame? Replay()
    {
        if (RulesVersion != DurakGame.RulesVersion)
        {
            return null;
        }

        var game = DurakGame.Create([.. Header.Seats.Select(player => player ?? new PlayerId(Guid.NewGuid()))], new SeededRandomSource(Header.Seed));
        return Moves.All(move => IsAccepted(game, move)) ? game : null;
    }

    private static bool IsAccepted(DurakGame game, StoredMove move)
    {
        return move.Command is { } command && move.Seat < game.Seats.Count && game.Execute(game.Seats[move.Seat], command).IsAccepted;
    }
}
