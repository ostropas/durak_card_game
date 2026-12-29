using System.Security.Cryptography;
using System.Text;
using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class RulesVersionTests
{
    private const int Games = 1000;

    private static readonly PlayerId[] Seats = [new(new Guid(1, 0, 0, new byte[8])), new(new Guid(2, 0, 0, new byte[8]))];

    [Theory]
    [InlineData(false, "CBAD9D6125397CF27464D38906CDF9F8C60756ACE654BE429244DBEAA9A3EA8A")]
    [InlineData(true, "51852AD4DA52B10B52DDEAD8DA3EA2C160C2C5EBAF0E75905342C5E926B6B61B")]
    public void RulesVersion_NamesTheGamesItPlays(bool withTakeBacks, string games)
    {
        var played = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, Games).Select(number => Play(number, withTakeBacks))))));

        // Different games mean that a match stored before this change replays differently: raise RulesVersion together with the hash.
        Assert.Equal((2, games), (DurakGame.RulesVersion, played));
    }

    private static string Play(int number, bool withTakeBacks)
    {
        var seed = new byte[SeededRandomSource.SeedLength];
        BitConverter.TryWriteBytes(seed, number);
        var game = DurakGame.Create(Seats, new SeededRandomSource(seed));
        var choices = new SeededRandomSource([.. seed.Reverse()]);
        var record = new StringBuilder(Describe(game));
        while (Moves(game, withTakeBacks) is { Count: > 0 } moves)
        {
            // Long tricks reach the attack limits, and random play hardly ever gets there.
            var attacks = moves.Where(move => move.Command is GameCommand.Attack).ToList();
            var options = number % 2 == 0 && attacks.Count > 0 ? attacks : moves;
            var (seat, command, text) = options[choices.NextBelow(options.Count)];
            game.Execute(Seats[seat], command);
            record.Append(text).Append(Describe(game));
        }

        return record.ToString();
    }

    private static List<(int Seat, GameCommand Command, string Text)> Moves(DurakGame game, bool withTakeBacks)
    {
        return
        [
            .. Enumerable.Range(0, Seats.Length)
                .SelectMany(seat => game.GetAvailableActions(Seats[seat]), (seat, command) => (seat, command, $"{seat}{Describe(command)}"))
                .Where(move => withTakeBacks || move.command is not GameCommand.TakeBack)
                .OrderBy(move => move.Item3, StringComparer.Ordinal),
        ];
    }

    private static string Describe(GameCommand command)
    {
        return command switch
        {
            GameCommand.Attack attack => $"a{Describe(attack.Card)}",
            GameCommand.Defend defend => $"d{Describe(defend.AttackCard)}{Describe(defend.Card)}",
            GameCommand.Transfer transfer => $"r{Describe(transfer.Card)}",
            GameCommand.Take => "t",
            GameCommand.Done => "e",
            GameCommand.TakeBack => "b",
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    private static string Describe(DurakGame game)
    {
        var view = game.GetViewFor(Seats[0]);
        var hands = Seats.Select(seat => string.Concat(game.GetViewFor(seat).Hand.Select(Describe)));
        var table = view.Table.Select(slot => $"{Describe(slot.Attack)}/{(slot.Defense is { } defense ? Describe(defense) : "")}");
        return $"[{string.Join('|', hands)};{string.Concat(table)};{Describe(view.Trump)};{view.DeckCount};{view.DiscardCount};{SeatOf(view.Attacker)};{SeatOf(view.Defender)};{(int)view.Phase};{SeatOf(view.Loser)}]";
    }

    private static string Describe(Card card)
    {
        return $"{(int)card.Rank}.{(int)card.Suit},";
    }

    private static int SeatOf(PlayerId? player)
    {
        return Array.FindIndex(Seats, seat => seat == player);
    }
}
