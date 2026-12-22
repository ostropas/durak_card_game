using System.Collections.Immutable;

namespace Durak.Domain;

internal static class StandardDeck
{
    public static ImmutableArray<Card> Shuffle(IRandomSource rng)
    {
        var cards = Enum.GetValues<Suit>()
            .SelectMany(_ => Enum.GetValues<Rank>(), (suit, rank) => new Card(rank, suit))
            .ToArray();

        for (var i = cards.Length - 1; i > 0; i--)
        {
            var j = rng.NextBelow(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }

        return [.. cards];
    }
}
