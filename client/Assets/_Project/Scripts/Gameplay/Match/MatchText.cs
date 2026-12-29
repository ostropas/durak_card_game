using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Durak.Client.UI.Widgets;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public static class MatchText
    {
        public const string NotEnoughCoins = "Not enough coins";

        public static string Opponent(MatchState state) => state.IsOpponentBot ? "Bot" : "Opponent";

        public static string OpponentName(MatchState state, SeatStatus status) => status switch
        {
            SeatStatus.Disconnected => "Offline",
            SeatStatus.PlayedByBot => "Bot",
            _ => Opponent(state)
        };

        public static string Status(MatchState state, IReadOnlyList<MatchAction> actions, Card selected, bool isMatchFound)
        {
            if (state == null)
            {
                return isMatchFound ? "Waiting for the opponent..." : "Looking for an opponent...";
            }

            if (state.IsFinished)
            {
                return "";
            }

            var moves = actions.Where(static action => action.Kind != MatchActionKind.TakeBack).ToArray();
            return state.IsDefending ? Defending(state, moves, selected) : Attacking(state, moves);
        }

        public static string TakeBack(MatchAction offer) => $"Take back · {AmountFormat.Grouped(offer.Price)}";

        public static string Reward(MatchEnded ended)
        {
            var coins = ended.Prize == 0 ? "" : $"+{AmountFormat.Grouped(ended.Prize)} coins";
            var rating = ended.RatingDelta == 0 ? "" : ended.RatingDelta.ToString("+0;-0", CultureInfo.InvariantCulture) + " rating";
            return (coins, rating) switch
            {
                ("", "") => "Rating unchanged",
                ("", _) => rating,
                (_, "") => coins,
                _ => $"{coins}    {rating}"
            };
        }

        private static string Defending(MatchState state, IReadOnlyList<MatchAction> actions, Card selected)
        {
            if (state.View.Phase == MatchPhase.Taking)
            {
                return "You take the cards";
            }

            if (actions.Count == 0)
            {
                return $"{Opponent(state)} is attacking";
            }

            if (actions.Any(action => action.Kind == MatchActionKind.Transfer && action.Card == selected))
            {
                return actions.Any(action => action.Kind == MatchActionKind.Defend && action.Card == selected)
                    ? "On a card: beat\nBeside: transfer"
                    : "Swipe up to transfer";
            }

            var canTransfer = actions.Any(static action => action.Kind == MatchActionKind.Transfer);
            if (state.IsTransferred)
            {
                return canTransfer ? "Transferred!\nBeat or transfer" : "Transferred!\nBeat or take";
            }

            if (canTransfer)
            {
                return "Beat, transfer or take";
            }

            return state.View.Table.Count(slot => slot.Defense == null) == 1 ? "Beat the card or take" : "Beat the cards or take";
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

            if (taking)
            {
                return "Throw in more?";
            }

            return actions.Any(static action => action.Kind == MatchActionKind.Done) ? "Throw in or finish" : "Throw in or wait";
        }
    }
}
