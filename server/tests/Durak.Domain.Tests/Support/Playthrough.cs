namespace Durak.Domain.Tests.Support;

internal sealed record Move(PlayerId Player, GameCommand Command, CommandResult Result);

internal sealed class Playthrough
{
    private const int MoveLimit = 10_000;
    private const int MinSeats = 2;
    private const int SeatCountVariants = 5;

    private readonly Random _choices;

    public Playthrough(int seed)
    {
        var seatCount = MinSeats + (int)((uint)seed % SeatCountVariants);
        Seats = [.. Enumerable.Range(1, seatCount).Select(number => new PlayerId(new Guid(number, 0, 0, new byte[8])))];
        Game = DurakGame.Create(Seats, new TestRandomSource(seed));
        _choices = new Random(~seed);
    }

    public IReadOnlyList<PlayerId> Seats { get; }

    public DurakGame Game { get; }

    public IEnumerable<Move> Moves()
    {
        for (var played = 0; played < MoveLimit; played++)
        {
            var options = Seats
                .SelectMany(player => Game.GetAvailableActions(player), (player, command) => (player, command))
                .ToList();

            if (options.Count == 0)
            {
                Assert.Equal(GamePhase.Finished, Game.GetViewFor(Seats[0]).Phase);
                yield break;
            }

            var (mover, chosen) = options[_choices.Next(options.Count)];
            yield return new Move(mover, chosen, Game.Execute(mover, chosen));
        }

        Assert.Fail($"The game did not end within {MoveLimit} moves.");
    }

    public (PlayerId Player, GameCommand Command) RandomCommand()
    {
        var deck = Cards.StandardDeck();
        var player = Seats[_choices.Next(Seats.Count)];
        var first = deck[_choices.Next(deck.Count)];
        var second = deck[_choices.Next(deck.Count)];

        GameCommand command = _choices.Next(6) switch
        {
            0 => new GameCommand.Attack(first),
            1 => new GameCommand.Defend(first, second),
            2 => new GameCommand.Transfer(first),
            3 => new GameCommand.Take(),
            4 => new GameCommand.TakeBack(),
            _ => new GameCommand.Done(),
        };

        return (player, command);
    }

    public string Describe()
    {
        return string.Join(" | ", Seats.Select(player => $"{Describe(Game.GetViewFor(player))};{MovesForward(player)}"));
    }

    private string MovesForward(PlayerId player)
    {
        return string.Join(',', Game.GetAvailableActions(player).Where(command => command is not GameCommand.TakeBack));
    }

    private static string Describe(PlayerView view)
    {
        return string.Join(
            ';',
            string.Join(',', view.Hand),
            string.Join(',', view.Seats),
            string.Join(',', view.Table),
            view.DeckCount,
            view.DiscardCount,
            view.Attacker,
            view.Defender,
            view.Phase,
            view.Loser);
    }
}
