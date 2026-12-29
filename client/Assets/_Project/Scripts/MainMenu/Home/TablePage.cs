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

        public void Show(int prize, bool locked)
        {
            _prize.SetText(AmountFormat.Grouped(prize));
            _lock.SetActive(locked);
            foreach (var card in _cards)
            {
                card.overrideSprite = locked ? _cardBack : null;
            }
        }

        public void PlayOpening(IMotionScheduler scheduler) => _fan.Play(scheduler);
    }
}
