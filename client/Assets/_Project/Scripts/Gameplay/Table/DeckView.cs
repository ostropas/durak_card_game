using Durak.Client.Gameplay.Cards;
using Durak.Client.UI.Theme;
using Durak.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Table
{
    [DisallowMultipleComponent]
    public sealed class DeckView : MonoBehaviour
    {
        [SerializeField] private GameObject _deck;
        [SerializeField] private GameObject _backs;
        [SerializeField] private CardView _trump;
        [SerializeField] private TMP_Text _count;
        [SerializeField] private GameObject _emptyDeck;
        [SerializeField] private Image _trumpSuit;
        [SerializeField] private ThemeGraphic _trumpInk;
        [SerializeField] private SuitSprites _suitSprites;
        [SerializeField] private GameObject _discard;
        [SerializeField, Tooltip("Of the deck and of the discard pile.")] private Image[] _cardBacks;

        public void Show(MatchView match)
        {
            var cardsAboveTrump = match.DeckCount - 1;
            _deck.SetActive(match.DeckCount > 0);
            _backs.SetActive(cardsAboveTrump > 0);
            _count.SetText("{0}", match.DeckCount);
            _trump.Show(match.Trump, dimmed: false);
            _emptyDeck.SetActive(match.DeckCount == 0);
            _trumpSuit.sprite = _suitSprites.Get(match.Trump.Suit);
            _trumpInk.SetToken(SuitSprites.Color(match.Trump.Suit));
            _discard.SetActive(match.DiscardCount > 0);
        }

        public void SetCardBack(Sprite cardBack)
        {
            foreach (var back in _cardBacks)
            {
                back.sprite = cardBack;
            }
        }

        public void Hide()
        {
            _deck.SetActive(false);
            _emptyDeck.SetActive(false);
            _discard.SetActive(false);
        }
    }
}
