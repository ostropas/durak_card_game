using System.Collections.Generic;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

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
        [SerializeField] private Image _cardBack;
        [SerializeField] private RectTransform _deck;
        [SerializeField] private AvatarView _avatar;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _cardCount;
        [SerializeField] private Image _cardCountIcon;
        [SerializeField] private GameObject _takes;

        private readonly List<CardBack> _backs = new();
        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private Sprite _shownBack;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void Show(string opponentName, AvatarId? avatarOrNullForBot, int cardCount, bool takes, bool isDeal)
        {
            gameObject.SetActive(true);
            _name.text = opponentName;
            _avatar.Show(avatarOrNullForBot);
            _cardCount.SetText("{0}", cardCount);
            _takes.SetActive(takes);
            ShowFan(cardCount, isDeal && !_settings.PerformanceMode.CurrentValue);
        }

        public void SetCardBack(Sprite cardBack)
        {
            _shownBack = cardBack;
            _cardCountIcon.sprite = cardBack;
            foreach (var back in _backs)
            {
                back.SetPicture(cardBack);
            }
        }

        public void Hide()
        {
            foreach (var back in _backs)
            {
                back.Hide();
            }

            gameObject.SetActive(false);
        }

        private void ShowFan(int cardCount, bool isDealt)
        {
            while (_backs.Count < cardCount)
            {
                _backs.Add(new CardBack(Instantiate(_cardBack, _fan), _shownBack));
            }

            var step = Mathf.Min(WidestStep, WidestFan / Mathf.Max(cardCount - 1, 1));
            var narrowing = step / WidestStep;
            for (var i = 0; i < _backs.Count; i++)
            {
                var back = _backs[i];
                if (i >= cardCount)
                {
                    back.Hide();
                    continue;
                }

                var isNew = !back.IsShown;
                var fromMiddle = i - (cardCount - 1) / 2f;
                back.Lay(
                    new Vector2(fromMiddle * step, -Mathf.Abs(fromMiddle) * DropPerCard * narrowing),
                    -fromMiddle * TiltPerCard * narrowing);
                if (isDealt && isNew)
                {
                    back.FlyFrom(_deck, (float)MatchFrames.Flight.TotalSeconds, (float)MatchFrames.DealTurnOfOpponentCard(i).TotalSeconds, _scheduler);
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var back in _backs)
            {
                back.Stop();
            }
        }

        private sealed class CardBack
        {
            private const float LiftScale = 0.18f;

            private readonly Image _picture;
            private readonly RectTransform _card;
            private MotionHandle _flight;
            private Vector2 _place;
            private Vector2 _toStart;
            private float _tilt;

            public CardBack(Image picture, Sprite cardBack)
            {
                _picture = picture;
                _card = picture.rectTransform;
                SetPicture(cardBack);
                _card.gameObject.SetActive(false);
            }

            public bool IsShown => _card.gameObject.activeSelf;

            public void SetPicture(Sprite cardBack) => _picture.sprite = cardBack;

            public void Hide()
            {
                Stop();
                _card.gameObject.SetActive(false);
            }

            public void Stop() => _flight.TryCancel();

            public void Lay(Vector2 place, float tilt)
            {
                _place = place;
                _tilt = tilt;
                _card.gameObject.SetActive(true);
                var isInFlight = _flight.IsActive();
                if (!isInFlight)
                {
                    Follow(1f);
                }
            }

            public void FlyFrom(Transform start, float seconds, float startsAfter, IMotionScheduler scheduler)
            {
                var fan = _card.parent;
                _toStart = (Vector2)fan.InverseTransformPoint(start.position) - (Vector2)_card.localPosition;
                _card.localScale = Vector3.zero;
                _flight = LMotion.Create(0f, 1f, seconds)
                    .WithDelay(startsAfter)
                    .WithEase(Ease.OutCubic)
                    .WithScheduler(scheduler)
                    .WithImmediateBind(false)
                    .Bind(this, static (progress, back) => back.Follow(progress));
            }

            private void Follow(float progress)
            {
                _card.anchoredPosition = _place + _toStart * (1f - progress);
                _card.localRotation = Quaternion.Euler(0f, 0f, _tilt * progress);
                _card.localScale = Vector3.one * (1f + LiftScale * Mathf.Sin(progress * Mathf.PI));
            }
        }
    }
}
