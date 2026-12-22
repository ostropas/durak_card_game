using System.Collections.Immutable;
using Durak.Bots;
using Durak.Domain;

namespace Durak.BotRunner;

internal static class BotMatch
{
    private const int MoveLimit = 10_000;

    public static ImmutableArray<PlayerId> Seats { get; } = [new(new Guid(1, 0, 0, new byte[8])), new(new Guid(2, 0, 0, new byte[8]))];

    public static void Play(ReadOnlySpan<byte> seed, TextWriter log)
    {
        var seedText = Convert.ToHexStringLower(seed);
        var game = DurakGame.Create(Seats, new SeededRandomSource(seed));
        log.WriteLine($"Seed: {seedText}");
        log.WriteLine(Text.Deal(game));

        var moveCount = 0;
        var moved = true;

        while (moved && moveCount < MoveLimit)
        {
            moved = false;

            foreach (var seat in Seats)
            {
                var command = EasyBot.Choose(game.GetViewFor(seat), game.GetAvailableActions(seat));
                if (command is null)
                {
                    continue;
                }

                var result = game.Execute(seat, command);
                if (!result.IsAccepted)
                {
                    throw new InvalidOperationException($"Seed {seedText}: {command} was rejected with {result.Rejection}.");
                }

                foreach (var gameEvent in result.Events)
                {
                    log.WriteLine(Text.Event(gameEvent));
                }

                moveCount++;
                moved = true;
            }
        }

        if (game.GetViewFor(Seats[0]).Phase != GamePhase.Finished)
        {
            throw new InvalidOperationException($"Seed {seedText}: the game did not finish after {moveCount} moves.");
        }
    }
}
