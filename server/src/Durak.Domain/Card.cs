namespace Durak.Domain;

public readonly record struct Card(Rank Rank, Suit Suit)
{
    public bool Beats(Card attack, Suit trump)
    {
        if (Suit == attack.Suit)
        {
            return Rank > attack.Rank;
        }

        return Suit == trump;
    }
}
