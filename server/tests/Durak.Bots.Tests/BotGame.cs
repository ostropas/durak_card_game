using Durak.Domain;

namespace Durak.Bots.Tests;

internal static class BotGame
{
    private const int RoundLimit = 10_000;

    private static readonly PlayerId[] Seats = [new(new Guid(1, 0, 0, new byte[8])), new(new Guid(2, 0, 0, new byte[8]))];

    public static (IReadOnlyList<GameEvent> Events, PlayerView FinalView) Play(int seed)
    {
        var seedBytes = new byte[SeededRandomSource.SeedLength];
        BitConverter.TryWriteBytes(seedBytes, seed);
        var game = DurakGame.Create(Seats, new SeededRandomSource(seedBytes));
        var events = new List<GameEvent>();

        for (var round = 0; round < RoundLimit; round++)
        {
            var moved = false;

            foreach (var seat in Seats)
            {
                var actions = game.GetAvailableActions(seat);
                var command = EasyBot.Choose(game.GetViewFor(seat), actions);
                if (command is null)
                {
                    continue;
                }

                Assert.Contains(command, actions);
                events.AddRange(game.Execute(seat, command).Events);
                moved = true;
            }

            if (!moved)
            {
                return (events, game.GetViewFor(Seats[0]));
            }
        }

        Assert.Fail($"The bots did not finish within {RoundLimit} rounds.");
        return default;
    }
}
