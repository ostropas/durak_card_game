using Durak.Domain;

namespace Durak.Bots;

public static class EasyBot
{
    public static GameCommand? Choose(PlayerView view, IReadOnlyList<GameCommand> actions)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(actions);

        var trump = view.Trump.Suit;

        var take = actions.OfType<GameCommand.Take>().FirstOrDefault();
        if (take is not null)
        {
            return PlainTransfer(actions, trump) ?? (GameCommand?)CheapestDefense(view, actions, trump) ?? take;
        }

        var attacks = actions.OfType<GameCommand.Attack>();
        if (view.Table.Count == 0)
        {
            return attacks.MinBy(attack => Cost(attack.Card, trump));
        }

        return attacks.Where(attack => attack.Card.Suit != trump).MinBy(attack => Cost(attack.Card, trump))
            ?? (GameCommand?)actions.OfType<GameCommand.Done>().FirstOrDefault();
    }

    private static GameCommand.Transfer? PlainTransfer(IReadOnlyList<GameCommand> actions, Suit trump)
    {
        return actions.OfType<GameCommand.Transfer>().FirstOrDefault(transfer => transfer.Card.Suit != trump);
    }

    private static GameCommand.Defend? CheapestDefense(PlayerView view, IReadOnlyList<GameCommand> actions, Suit trump)
    {
        var defenses = actions.OfType<GameCommand.Defend>().ToList();
        var everyCardHasAnAnswer = view.Table
            .Where(slot => slot.Defense is null)
            .All(slot => defenses.Any(defense => defense.AttackCard == slot.Attack));

        return everyCardHasAnAnswer ? defenses.MinBy(defense => Cost(defense.Card, trump)) : null;
    }

    private static (bool IsTrump, Rank Rank) Cost(Card card, Suit trump)
    {
        return (card.Suit == trump, card.Rank);
    }
}
