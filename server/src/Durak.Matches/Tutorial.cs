using System.Buffers.Binary;
using Durak.Domain;

namespace Durak.Matches;

internal static class Tutorial
{
    private const long Deal = 5841481;
    private const int CardsOfTheGuidedTricks = 8;

    private static readonly GameCommand[] GuidedMoves =
    [
        new GameCommand.Attack(new Card(Rank.Six, Suit.Spades)),
        new GameCommand.Attack(new Card(Rank.Jack, Suit.Diamonds)),
        new GameCommand.Done(),
        new GameCommand.Defend(new Card(Rank.Seven, Suit.Diamonds), new Card(Rank.Queen, Suit.Diamonds)),
        new GameCommand.Defend(new Card(Rank.Queen, Suit.Clubs), new Card(Rank.Six, Suit.Hearts)),
    ];

    public static byte[] CreateSeed()
    {
        var seed = new byte[SeededRandomSource.SeedLength];
        BinaryPrimitives.WriteInt64LittleEndian(seed, Deal);
        return seed;
    }

    public static bool IsDealtFrom(byte[] seed)
    {
        return seed.AsSpan().SequenceEqual(CreateSeed());
    }

    public static IReadOnlyList<GameCommand> Offer(PlayerView view, IReadOnlyList<GameCommand> available)
    {
        return view.DiscardCount < CardsOfTheGuidedTricks
            ? [.. GuidedMoves.Where(available.Contains).Take(1)]
            : [.. available.Where(move => move is not GameCommand.TakeBack)];
    }
}
