using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.UI.Widgets;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchText
    {
        private readonly ITexts _texts;

        public MatchText(ITexts texts) => _texts = texts;

        public string NotEnoughCoins => _texts.Get(TextId.NotEnoughCoins);

        public (string Name, AvatarId? AvatarOrNullForBot) Opponent(MatchState state, SeatStatus status)
        {
            var playerOrNullForBot = status == SeatStatus.PlayedByBot ? null : state.Opponent.Player;
            var name = status == SeatStatus.Disconnected
                ? _texts.Get(TextId.Offline)
                : playerOrNullForBot?.Nickname ?? _texts.Get(TextId.Bot);
            return (name, playerOrNullForBot?.Avatar);
        }

        public string Status(MatchState state, IReadOnlyList<MatchAction> actions, Card selected, bool isMatchFound)
        {
            if (state == null)
            {
                return _texts.Get(isMatchFound ? TextId.WaitingForOpponent : TextId.LookingForOpponent);
            }

            if (state.IsFinished)
            {
                return "";
            }

            var moves = actions.Where(static action => action.Kind != MatchActionKind.TakeBack).ToArray();
            return state.IsDefending ? Defending(state, moves, selected) : _texts.Get(Attacking(state, moves));
        }

        public string TakeBack(MatchAction offer) => _texts.Get(TextId.TakeBackForPrice, AmountFormat.Grouped(offer.Price));

        public (string Title, string Details) Result(MatchState state)
        {
            var (title, details) = state.View.Loser switch
            {
                null => (TextId.Draw, TextId.NobodyIsDurak),
                { } loser when loser == state.View.Seat => (TextId.YouLose, TextId.YouAreDurak),
                _ when state.IsConceded => (TextId.YouWin, TextId.OpponentLeft),
                _ => (TextId.YouWin, AboutOpponent(state, TextId.OpponentIsDurak, TextId.BotIsDurak))
            };
            return (_texts.Get(title), _texts.Get(details));
        }

        public string Reward(MatchEnded ended)
        {
            var coins = ended.Prize == 0 ? "" : _texts.Get(TextId.CoinsWon, ended.Prize, AmountFormat.Grouped(ended.Prize));
            var rating = ended.RatingDelta == 0
                ? ""
                : _texts.Get(TextId.RatingChange, ended.RatingDelta.ToString("+0;-0", CultureInfo.InvariantCulture));
            return (coins, rating) switch
            {
                ("", "") => _texts.Get(TextId.RatingUnchanged),
                ("", _) => rating,
                (_, "") => coins,
                _ => $"{coins}    {rating}"
            };
        }

        private string Defending(MatchState state, IReadOnlyList<MatchAction> actions, Card selected)
        {
            if (state.View.Phase == MatchPhase.Taking)
            {
                return _texts.Get(TextId.YouTakeCards);
            }

            if (actions.Count == 0)
            {
                return _texts.Get(AboutOpponent(state, TextId.OpponentAttacks, TextId.BotAttacks));
            }

            if (actions.Any(action => action.Kind == MatchActionKind.Transfer && action.Card == selected))
            {
                return _texts.Get(actions.Any(action => action.Kind == MatchActionKind.Defend && action.Card == selected)
                    ? TextId.BeatOnCardTransferBeside
                    : TextId.SwipeUpToTransfer);
            }

            var canTransfer = actions.Any(static action => action.Kind == MatchActionKind.Transfer);
            if (state.IsTransferred)
            {
                return _texts.Get(canTransfer ? TextId.TransferredBeatOrTransfer : TextId.TransferredBeatOrTake);
            }

            return canTransfer
                ? _texts.Get(TextId.BeatTransferOrTake)
                : _texts.Get(TextId.BeatOrTake, state.View.Table.Count(static slot => slot.Defense == null));
        }

        private static TextId Attacking(MatchState state, IReadOnlyList<MatchAction> actions)
        {
            var taking = state.View.Phase == MatchPhase.Taking;
            if (actions.Count == 0)
            {
                return taking
                    ? AboutOpponent(state, TextId.OpponentTakesCards, TextId.BotTakesCards)
                    : AboutOpponent(state, TextId.OpponentDefends, TextId.BotDefends);
            }

            if (state.View.Table.Length == 0)
            {
                return TextId.YourAttack;
            }

            if (taking)
            {
                return TextId.ThrowInMore;
            }

            return actions.Any(static action => action.Kind == MatchActionKind.Done) ? TextId.ThrowInOrFinish : TextId.ThrowInOrWait;
        }

        private static TextId AboutOpponent(MatchState state, TextId player, TextId bot) => state.IsOpponentBot ? bot : player;
    }
}
