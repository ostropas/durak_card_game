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
            GameCommand.Take => "Take",
            GameCommand.Done => "Done",
            GameCommand.Concede => "Concede",
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    public static GameCommand Read(string text)
    {
        return text.Split(' ') switch
        {
            ["Attack", var card] => new GameCommand.Attack(ReadCard(card)),
            ["Defend", var attackCard, var card] => new GameCommand.Defend(ReadCard(attackCard), ReadCard(card)),
            ["Take"] => new GameCommand.Take(),
            ["Done"] => new GameCommand.Done(),
            ["Concede"] => new GameCommand.Concede(),
            _ => throw new FormatException($"'{text}' is not a command."),
        };
    }

    private static string Write(Card card)
    {
        return $"{card.Rank}-{card.Suit}";
    }

    private static Card ReadCard(string text)
    {
        var parts = text.Split('-');
        return new Card(Enum.Parse<Rank>(parts[0]), Enum.Parse<Suit>(parts[1]));
    }
}
