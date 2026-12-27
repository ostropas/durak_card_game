using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchModel
    {
        // Null until the cards of a match are dealt.
        ReadOnlyReactiveProperty<MatchState> State { get; }
        ReadOnlyReactiveProperty<SeatStatus> OpponentStatus { get; }
        ReadOnlyReactiveProperty<bool> IsMatchFound { get; }
        ReadOnlyReactiveProperty<NextMatchStage> NextMatchSearch { get; }
    }
}
