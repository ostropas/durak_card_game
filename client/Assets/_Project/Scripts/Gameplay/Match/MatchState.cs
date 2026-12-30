using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchState
    {
        public MatchState(
            int version,
            IReadOnlyList<MatchEvent> eventsSincePrevious,
            MatchView view,
            IReadOnlyList<MatchAction> availableActions,
            SeatClock clock,
            MatchSeat opponent)
        {
            Version = version;
            EventsSincePrevious = eventsSincePrevious;
            View = view;
            AvailableActions = availableActions;
            Clock = clock;
            Opponent = opponent;
        }

        public int Version { get; }
        public IReadOnlyList<MatchEvent> EventsSincePrevious { get; }
        public MatchView View { get; }
        public IReadOnlyList<MatchAction> AvailableActions { get; }
        public SeatClock Clock { get; }
        public MatchSeat Opponent { get; }

        public bool IsOpponentBot => Opponent.IsBot;
        public bool IsFinished => View.Phase == MatchPhase.Finished;
        public bool IsConceded => EventsSincePrevious.Any(static played => played.Kind == MatchEventKind.Conceded);
        public bool IsTransferred => EventsSincePrevious.Any(static played => played.Kind == MatchEventKind.CardTransferred);
        public bool IsDefending => View.Defender == View.Seat;
        public int OpponentSeat => 1 - View.Seat;

        public MatchState UnplayableStep(MatchView view) => new(Version, EventsSincePrevious, view, Array.Empty<MatchAction>(), null, Opponent);
    }
}
