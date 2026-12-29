namespace Durak.Domain.Tests.Support;

internal static class Command
{
    public static GameCommand Take { get; } = new GameCommand.Take();

    public static GameCommand Done { get; } = new GameCommand.Done();

    public static GameCommand TakeBack { get; } = new GameCommand.TakeBack();

    public static GameCommand Attack(string card)
    {
        return new GameCommand.Attack(Cards.Card(card));
    }

    public static GameCommand Defend(string attackCard, string card)
    {
        return new GameCommand.Defend(Cards.Card(attackCard), Cards.Card(card));
    }

    public static GameCommand Transfer(string card)
    {
        return new GameCommand.Transfer(Cards.Card(card));
    }
}
