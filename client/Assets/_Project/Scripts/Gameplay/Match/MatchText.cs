using System.Linq;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public static class MatchText
    {
        // Every quick match is against a bot so far.
        public const string Opponent = "Bot";

        public static string Status(MatchState state)
        {
            if (state == null)
            {
                return "Looking for a match...";
            }

            if (state.IsFinished)
            {
                return "";
            }

            return state.IsDefending ? Defending(state) : Attacking(state);
        }

        private static string Defending(MatchState state)
        {
            if (state.View.Phase == MatchPhase.Taking)
            {
                return "You take the cards";
            }

            return state.AvailableActions.Count == 0
                ? $"{Opponent} is attacking"
                : state.View.Table.Count(slot => slot.Defense == null) == 1 ? "Beat the card or take" : "Beat the cards or take";
        }

        private static string Attacking(MatchState state)
        {
            var taking = state.View.Phase == MatchPhase.Taking;
            if (state.AvailableActions.Count == 0)
            {
                return taking ? $"{Opponent} takes the cards" : $"{Opponent} is defending";
            }

            if (state.View.Table.Length == 0)
            {
                return "Your attack: play any card";
            }

            return taking ? "Throw in more?" : "Throw in or finish";
        }
    }
}
