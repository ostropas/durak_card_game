using System;
using Durak.Client.UI.Widgets;
using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.MainMenu.Home
{
    [DisallowMultipleComponent]
    public sealed class TablePage : MonoBehaviour
    {
        [SerializeField] private TMP_Text _prize;
        [SerializeField] private CardFanWave _fan;
        [SerializeField] private Image[] _cards;
        [SerializeField] private Sprite _cardBack;
        [SerializeField] private GameObject _lock;
        [SerializeField] private Hand[] _handsByEntry;

        public void DealHandOf(int table)
        {
            var hand = _handsByEntry[Math.Min(table, _handsByEntry.Length - 1)].Cards;
            for (var i = 0; i < _cards.Length; i++)
            {
                _cards[i].sprite = hand[i];
            }
        }

        public void Show(long prize, bool locked)
        {
            _prize.SetText(AmountFormat.Grouped(prize));
            _lock.SetActive(locked);
            foreach (var card in _cards)
            {
                card.overrideSprite = locked ? _cardBack : null;
            }
        }

        public void PlayOpening(IMotionScheduler scheduler) => _fan.Play(scheduler);

        [Serializable]
        private struct Hand
        {
            public Sprite[] Cards;
        }
    }
}
