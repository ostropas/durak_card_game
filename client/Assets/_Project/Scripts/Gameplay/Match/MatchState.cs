using System.Collections.Generic;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchState
    {
        public MatchState(int version, MatchView view, IReadOnlyList<MatchAction> availableActions)
        {
            Version = version;
            View = view;
            AvailableActions = availableActions;
        }

        public int Version { get; }
        public MatchView View { get; }
        public IReadOnlyList<MatchAction> AvailableActions { get; }

        public bool IsFinished => View.Phase == MatchPhase.Finished;
        public bool IsDefending => View.Defender == View.Seat;
        public int OpponentSeat => 1 - View.Seat;
    }
}
