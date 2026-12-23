using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Durak.Client.Gameplay.Opponent
{
    [DisallowMultipleComponent]
    public sealed class OpponentView : MonoBehaviour
    {
        private const float WidestStep = 66f;
        private const float WidestFan = 366f;
        private const float TiltPerCard = 9f;
        private const float DropPerCard = 8f;

        [SerializeField] private RectTransform _fan;
        [SerializeField] private RectTransform _cardBack;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _cardCount;
        [SerializeField] private GameObject _takes;

        private readonly List<RectTransform> _backs = new();

        public void Show(string opponentName, int cardCount, bool takes)
        {
            gameObject.SetActive(true);
            _name.text = opponentName;
            _cardCount.SetText("{0}", cardCount);
            _takes.SetActive(takes);
            ShowFan(cardCount);
        }

        public void Hide() => gameObject.SetActive(false);

        private void ShowFan(int cardCount)
        {
            while (_backs.Count < cardCount)
            {
                _backs.Add(Instantiate(_cardBack, _fan));
            }

            var step = Mathf.Min(WidestStep, WidestFan / Mathf.Max(cardCount - 1, 1));
            var narrowing = step / WidestStep;
            for (var i = 0; i < _backs.Count; i++)
            {
                _backs[i].gameObject.SetActive(i < cardCount);
                var fromMiddle = i - (cardCount - 1) / 2f;
                _backs[i].anchoredPosition = new Vector2(fromMiddle * step, -Mathf.Abs(fromMiddle) * DropPerCard * narrowing);
                _backs[i].localRotation = Quaternion.Euler(0f, 0f, -fromMiddle * TiltPerCard * narrowing);
            }
        }
    }
}
