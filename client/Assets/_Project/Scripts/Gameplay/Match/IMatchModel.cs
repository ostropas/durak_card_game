using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchModel
    {
        // Null while the player waits for a match.
        ReadOnlyReactiveProperty<MatchState> State { get; }
        ReadOnlyReactiveProperty<SeatStatus> OpponentStatus { get; }
    }
}
