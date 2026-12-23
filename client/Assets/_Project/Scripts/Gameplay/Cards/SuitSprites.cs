using System;
using Durak.Client.UI.Theme;
using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    [CreateAssetMenu(menuName = "Durak/Suit Sprites", fileName = "SuitSprites")]
    public sealed class SuitSprites : ScriptableObject
    {
        [SerializeField] private Sprite _clubs;
        [SerializeField] private Sprite _diamonds;
        [SerializeField] private Sprite _hearts;
        [SerializeField] private Sprite _spades;

        public Sprite Get(Suit suit) => suit switch
        {
            Suit.Clubs => _clubs,
            Suit.Diamonds => _diamonds,
            Suit.Hearts => _hearts,
            Suit.Spades => _spades,
            _ => throw new ArgumentOutOfRangeException(nameof(suit), suit, null)
        };

        public static ThemeColor Color(Suit suit) => suit is Suit.Diamonds or Suit.Hearts ? ThemeColor.Red : ThemeColor.CardInk;
    }
}
