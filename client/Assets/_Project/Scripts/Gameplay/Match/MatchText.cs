using System.Collections.Generic;
using System.Linq;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public static class MatchText
    {
        public static string Opponent(MatchState state) => state.IsOpponentBot ? "Bot" : "Opponent";

        public static string OpponentName(MatchState state, SeatStatus status) => status switch
        {
            SeatStatus.Disconnected => "Offline",
            SeatStatus.PlayedByBot => "Bot",
            _ => Opponent(state)
        };

        public static string Status(MatchState state, IReadOnlyList<MatchAction> actions, bool isMatchFound)
        {
            if (state == null)
            {
                return isMatchFound ? "Waiting for the opponent..." : "Looking for an opponent...";
            }

            if (state.IsFinished)
            {
                return "";
            }

            return state.IsDefending ? Defending(state, actions) : Attacking(state, actions);
        }

        private static string Defending(MatchState state, IReadOnlyList<MatchAction> actions)
        {
            if (state.View.Phase == MatchPhase.Taking)
            {
                return "You take the cards";
            }

            return actions.Count == 0
                ? $"{Opponent(state)} is attacking"
                : state.View.Table.Count(slot => slot.Defense == null) == 1 ? "Beat the card or take" : "Beat the cards or take";
        }

        private static string Attacking(MatchState state, IReadOnlyList<MatchAction> actions)
        {
            var taking = state.View.Phase == MatchPhase.Taking;
            if (actions.Count == 0)
            {
                return taking ? $"{Opponent(state)} takes the cards" : $"{Opponent(state)} is defending";
            }

            if (state.View.Table.Length == 0)
            {
                return "Your attack: play any card";
            }

            return taking ? "Throw in more?" : "Throw in or finish";
        }
    }
}
