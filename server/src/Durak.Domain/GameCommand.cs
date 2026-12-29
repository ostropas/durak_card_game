namespace Durak.Domain;

public abstract record GameCommand
{
    private GameCommand()
    {
    }

    public sealed record Attack(Card Card) : GameCommand;

    public sealed record Defend(Card AttackCard, Card Card) : GameCommand;

    public sealed record Transfer(Card Card) : GameCommand;

    public sealed record Take : GameCommand;

    public sealed record Done : GameCommand;

    public sealed record TakeBack : GameCommand;

    public sealed record Concede : GameCommand;
}
