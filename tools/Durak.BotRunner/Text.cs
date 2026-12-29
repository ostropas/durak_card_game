using Durak.Domain;

namespace Durak.BotRunner;

internal static class Text
{
    public static string Deal(DurakGame game)
    {
        var views = BotMatch.Seats.Select(game.GetViewFor).ToList();
        var hands = views.Select((view, index) => $"{Player(BotMatch.Seats[index])}: {string.Join(' ', view.Hand.Select(Card))}");
        var opening = $"Trump: {Card(views[0].Trump)}. {Player(views[0].Attacker)} attacks first.";

        return string.Join(Environment.NewLine, hands.Append(opening));
    }

    public static string Event(GameEvent gameEvent)
    {
        return gameEvent switch
        {
            GameEvent.CardAttacked attacked => $"{Player(attacked.Player)} attacks with {Card(attacked.Card)}",
            GameEvent.CardDefended defended => $"{Player(defended.Player)} beats {Card(defended.AttackCard)} with {Card(defended.Card)}",
            GameEvent.CardTransferred transferred => $"{Player(transferred.Player)} transfers with {Card(transferred.Card)}",
            GameEvent.TakeDeclared taking => $"{Player(taking.Player)} takes",
            GameEvent.PlayerDone done => $"{Player(done.Player)} is done",
            GameEvent.TrickBeaten beaten => $"  {beaten.CardCount} cards go to the discard pile",
            GameEvent.CardsTaken taken => $"  {Player(taken.Player)} picks up {taken.CardCount} cards",
            GameEvent.CardsDrawn drawn => $"  {Player(drawn.Player)} draws {drawn.CardCount}",
            GameEvent.TurnChanged turn => $"  {Player(turn.Attacker)} attacks {Player(turn.Defender)}",
            GameEvent.GameEnded { Loser: { } loser } => $"{Player(loser)} is the durak",
            GameEvent.GameEnded => "Draw",
            _ => throw new ArgumentOutOfRangeException(nameof(gameEvent)),
        };
    }

    private static string Player(PlayerId player)
    {
        return $"Bot {BotMatch.Seats.IndexOf(player) + 1}";
    }

    private static string Card(Card card)
    {
        var rank = card.Rank switch
        {
            Rank.Jack => "J",
            Rank.Queen => "Q",
            Rank.King => "K",
            Rank.Ace => "A",
            _ => ((int)card.Rank).ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        var suit = card.Suit switch
        {
            Suit.Clubs => '♣',
            Suit.Diamonds => '♦',
            Suit.Hearts => '♥',
            Suit.Spades => '♠',
            _ => throw new ArgumentOutOfRangeException(nameof(card)),
        };

        return $"{rank}{suit}";
    }
}
