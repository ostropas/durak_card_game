using System.Collections.Generic;
using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchModel
    {
        // Null until the cards of a match are dealt.
        ReadOnlyReactiveProperty<MatchState> State { get; }
        ReadOnlyReactiveProperty<IReadOnlyList<Card>> CardsBeingPlayed { get; }
        ReadOnlyReactiveProperty<SeatStatus> OpponentStatus { get; }
        ReadOnlyReactiveProperty<bool> IsMatchFound { get; }
        ReadOnlyReactiveProperty<NextMatchSearchState> NextMatchSearch { get; }
        // Null until the server has stored the result of the match.
        ReadOnlyReactiveProperty<MatchEnded> Reward { get; }
        Observable<Unit> TakeBackRefused { get; }
    }
}
