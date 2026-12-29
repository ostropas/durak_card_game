using Durak.Domain;

namespace Durak.Persistence;

internal static class CommandText
{
    public static string Write(GameCommand command)
    {
        return command switch
        {
            GameCommand.Attack attack => $"Attack {Write(attack.Card)}",
            GameCommand.Defend defend => $"Defend {Write(defend.AttackCard)} {Write(defend.Card)}",
            GameCommand.Transfer transfer => $"Transfer {Write(transfer.Card)}",
            GameCommand.Take => "Take",
            GameCommand.Done => "Done",
            GameCommand.TakeBack => "TakeBack",
            GameCommand.Concede => "Concede",
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    public static GameCommand? TryRead(string text)
    {
        return text.Split(' ') switch
        {
            ["Attack", var first] when TryReadCard(first) is { } card => new GameCommand.Attack(card),
            ["Defend", var first, var second] when TryReadCard(first) is { } attackCard && TryReadCard(second) is { } card => new GameCommand.Defend(attackCard, card),
            ["Transfer", var first] when TryReadCard(first) is { } card => new GameCommand.Transfer(card),
            ["Take"] => new GameCommand.Take(),
            ["Done"] => new GameCommand.Done(),
            ["TakeBack"] => new GameCommand.TakeBack(),
            ["Concede"] => new GameCommand.Concede(),
            _ => null,
        };
    }

    private static string Write(Card card)
    {
        return $"{card.Rank}-{card.Suit}";
    }

    private static Card? TryReadCard(string text)
    {
        return text.Split('-') is [var rankText, var suitText] && Enum.TryParse<Rank>(rankText, out var rank) && Enum.TryParse<Suit>(suitText, out var suit)
            ? new Card(rank, suit)
            : null;
    }
}
