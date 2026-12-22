namespace Durak.Domain.Tests.Support;

internal static class Cards
{
    public static Card Card(string text)
    {
        var rank = text[..^1] switch
        {
            "6" => Rank.Six,
            "7" => Rank.Seven,
            "8" => Rank.Eight,
            "9" => Rank.Nine,
            "10" => Rank.Ten,
            "J" => Rank.Jack,
            "Q" => Rank.Queen,
            "K" => Rank.King,
            "A" => Rank.Ace,
            _ => throw new ArgumentException($"Unknown rank in '{text}'.", nameof(text)),
        };

        var suit = text[^1] switch
        {
            '♣' => Suit.Clubs,
            '♦' => Suit.Diamonds,
            '♥' => Suit.Hearts,
            '♠' => Suit.Spades,
            _ => throw new ArgumentException($"Unknown suit in '{text}'.", nameof(text)),
        };

        return new Card(rank, suit);
    }

    public static IReadOnlyList<Card> Hand(string text)
    {
        return [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Card)];
    }

    public static IReadOnlyList<Card> StandardDeck()
    {
        return [.. Enum.GetValues<Suit>().SelectMany(_ => Enum.GetValues<Rank>(), (suit, rank) => new Card(rank, suit))];
    }
}
