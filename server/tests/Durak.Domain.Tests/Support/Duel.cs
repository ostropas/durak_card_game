namespace Durak.Domain.Tests.Support;

internal sealed class Duel
{
    public static readonly PlayerId Alice = new(new Guid(1, 0, 0, new byte[8]));
    public static readonly PlayerId Bob = new(new Guid(2, 0, 0, new byte[8]));

    private Duel(DurakGame game)
    {
        Game = game;
    }

    public DurakGame Game { get; }

    public static Duel Deal(string alice, string bob, string stock = "", int randomValue = 0)
    {
        var aliceHand = Cards.Hand(alice);
        var bobHand = Cards.Hand(bob);
        var deck = aliceHand.Zip(bobHand, (first, second) => new[] { first, second })
            .SelectMany(pair => pair)
            .Concat(Cards.Hand(stock))
            .ToList();

        return new Duel(DurakGame.Create([Alice, Bob], deck, new StubRandomSource(randomValue)));
    }

    public CommandResult Execute(PlayerId player, GameCommand command)
    {
        return Game.Execute(player, command);
    }

    public IReadOnlyList<GameEvent> Accept(PlayerId player, GameCommand command)
    {
        var result = Game.Execute(player, command);
        Assert.True(result.IsAccepted, $"{command} was rejected: {result.Rejection}");
        return result.Events;
    }

    public PlayerView View(PlayerId player)
    {
        return Game.GetViewFor(player);
    }
}
