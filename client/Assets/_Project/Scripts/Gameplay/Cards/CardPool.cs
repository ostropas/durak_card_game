using System.Collections.Generic;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardPool : MonoBehaviour
    {
        [SerializeField] private CardView _prefab;

        private readonly List<CardView> _cards = new();
        private readonly Subject<Card> _tapped = new();

        public Observable<Card> Tapped => _tapped;

        // A later index is drawn over an earlier one.
        public CardView Get(int index)
        {
            while (_cards.Count <= index)
            {
                var card = Instantiate(_prefab, transform);
                card.Tapped.Subscribe(_tapped, static (tapped, all) => all.OnNext(tapped)).AddTo(this);
                _cards.Add(card);
            }

            _cards[index].gameObject.SetActive(true);
            return _cards[index];
        }

        public void HideFrom(int index)
        {
            for (var i = index; i < _cards.Count; i++)
            {
                _cards[i].gameObject.SetActive(false);
            }
        }

        private void OnDestroy() => _tapped.Dispose();
    }
}
