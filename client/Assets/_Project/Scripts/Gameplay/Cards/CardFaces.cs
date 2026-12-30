using System;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    [CreateAssetMenu(menuName = "Durak/Card Faces", fileName = "CardFaces")]
    public sealed class CardFaces : ScriptableObject
    {
        private const string Order = "From the six to the ace.";

        [SerializeField, Tooltip(Order)] private Sprite[] _clubs;
        [SerializeField, Tooltip(Order)] private Sprite[] _diamonds;
        [SerializeField, Tooltip(Order)] private Sprite[] _hearts;
        [SerializeField, Tooltip(Order)] private Sprite[] _spades;
        [SerializeField, Tooltip(Order)] private Sprite[] _ranks;

        public Sprite Get(Card card) => Of(card.Suit)[card.Rank - Rank.Six];

        public Sprite GetRank(Rank rank) => _ranks[rank - Rank.Six];

        private Sprite[] Of(Suit suit) => suit switch
        {
            Suit.Clubs => _clubs,
            Suit.Diamonds => _diamonds,
            Suit.Hearts => _hearts,
            Suit.Spades => _spades,
            _ => throw new ArgumentOutOfRangeException(nameof(suit), suit, null)
        };
    }
}
