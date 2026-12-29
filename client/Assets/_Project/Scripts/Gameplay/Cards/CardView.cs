using System;
using Durak.Client.UI.Theme;
using Durak.Contracts;
using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardView : MonoBehaviour
    {
        public const float Aspect = 1.4f;

        private const float LiftScale = 0.18f;
        private const float CarriedScale = 1.08f;
        private const float SwingDegrees = 7f;

        private const float FaceUpAtProgress = 0.6f;

        private const float CoveringShareOfHeight = 0.65f;

        [SerializeField] private ThemeGraphic _face;
        [SerializeField] private TMP_Text _rank;
        [SerializeField] private Image[] _suits;
        [SerializeField] private ThemeGraphic[] _ink;
        [SerializeField] private GameObject _highlight;
        [SerializeField] private GameObject _back;
        [SerializeField] private SuitSprites _suitSprites;

        private MotionHandle _motion;
        private Vector2 _from;
        private Vector2 _to;
        private float _fromWidth;
        private float _shownWidth;
        private float _fromTilt;
        private float _shownTilt;
        private float _lift;
        private float _swing;
        private bool _isFaceDown;
        private bool _isBackShown;
        private bool _isPlayed;

        public Card Card { get; private set; }
        public CardArea Area { get; private set; }

        public float Width { get; private set; }
        public float Tilt { get; private set; }

        public bool IsMoving => _motion.IsActive();
        public bool IsPickedUp { get; private set; }
        public bool IsInHand => gameObject.activeSelf && Area == CardArea.Hand && !_isFaceDown && !_isPlayed;

        public void Show(CardPlace place, CardArea area)
        {
            Area = area;
            _isPlayed = place.IsPlayed;
            Show(place.Card, place.IsDimmed);
            _highlight.SetActive(place.IsHighlighted);
        }

        public void Show(Card card, bool dimmed)
        {
            Card = card;
            _rank.text = Label(card.Rank);
            foreach (var suit in _suits)
            {
                suit.sprite = _suitSprites.Get(card.Suit);
            }

            foreach (var ink in _ink)
            {
                ink.SetToken(SuitSprites.Color(card.Suit));
            }

            _face.SetToken(dimmed ? ThemeColor.CardFaceDimmed : ThemeColor.CardFace);
            _highlight.SetActive(false);
        }

        public void Place(Vector2 position, float width, float tilt)
        {
            IsPickedUp = false;
            MoveAtOnce(position, width, tilt);
        }

        public void PlaceFaceDown(Vector2 position, float width)
        {
            Place(position, width, 0f);
            _isFaceDown = true;
            Pose(position, width, 0f, turned: 0f);
        }

        public void SlideTo(Vector2 position, float width, float tilt, float seconds, IMotionScheduler scheduler) =>
            MoveTo(position, width, tilt, seconds, 0f, scheduler, lift: 0f, swing: 0f);

        public void FlyTo(Vector2 position, float width, float tilt, float seconds, float startsAfter, IMotionScheduler scheduler)
        {
            var left = transform.localPosition.x - position.x;
            MoveTo(position, width, tilt, seconds, startsAfter, scheduler, LiftScale, Mathf.Approximately(left, 0f) ? 0f : Mathf.Sign(left) * SwingDegrees);
        }

        public void PickUp()
        {
            if (!IsPickedUp)
            {
                IsPickedUp = true;
                Width *= CarriedScale;
            }
        }

        public void Carry(Vector2 position) => MoveAtOnce(position, Width, Tilt);

        public bool LiesOn(CardView other)
        {
            var reach = (Width + other.Width) / 2f;
            var distance = transform.localPosition - other.transform.localPosition;
            return Mathf.Abs(distance.x) < reach && Mathf.Abs(distance.y) < reach * Aspect * CoveringShareOfHeight;
        }

        public float DistanceTo(CardView other) => Vector2.Distance(transform.localPosition, other.transform.localPosition);

        private void MoveAtOnce(Vector2 position, float width, float tilt)
        {
            _motion.TryCancel();
            _to = position;
            Width = width;
            Tilt = tilt;
            _isFaceDown = false;
            Pose(position, width, tilt, turned: 1f);
        }

        private void MoveTo(Vector2 position, float width, float tilt, float seconds, float startsAfter, IMotionScheduler scheduler, float lift, float swing)
        {
            IsPickedUp = false;
            if (position == _to && Mathf.Approximately(width, Width) && Mathf.Approximately(tilt, Tilt))
            {
                return;
            }

            if (seconds <= 0f)
            {
                Place(position, width, tilt);
                return;
            }

            _motion.TryCancel();
            var stillShowsBack = _isFaceDown && _isBackShown;
            _isFaceDown = stillShowsBack;
            _from = transform.localPosition;
            _fromWidth = _shownWidth;
            _fromTilt = _shownTilt;
            _to = position;
            Width = width;
            Tilt = tilt;
            _lift = lift;
            _swing = swing;
            var waits = startsAfter > 0f;
            if (waits)
            {
                transform.localScale = Vector3.zero;
            }

            _motion = LMotion.Create(0f, 1f, seconds)
                .WithDelay(startsAfter)
                .WithEase(Ease.OutCubic)
                .WithScheduler(scheduler)
                .WithImmediateBind(!waits)
                .Bind(this, static (progress, card) => card.Follow(progress));
        }

        private void Follow(float progress)
        {
            var height = Mathf.Sin(progress * Mathf.PI);
            Pose(
                Vector2.LerpUnclamped(_from, _to, progress),
                Mathf.LerpUnclamped(_fromWidth, Width, progress),
                Mathf.LerpUnclamped(_fromTilt, Tilt, progress),
                _isFaceDown ? Mathf.Clamp01(progress / FaceUpAtProgress) : 1f,
                1f + _lift * height,
                _swing * height);
            if (progress >= 1f)
            {
                _isFaceDown = false;
            }
        }

        private void Pose(Vector2 position, float width, float tilt, float turned, float lift = 1f, float swing = 0f)
        {
            _shownWidth = width * lift;
            _shownTilt = tilt + swing;
            var scale = _shownWidth / ((RectTransform)transform).rect.width;
            var facing = Mathf.Cos(turned * Mathf.PI);
            transform.localPosition = position;
            transform.localScale = new Vector3(scale * Mathf.Abs(facing), scale, 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, _shownTilt);
            ShowBack(facing > 0f);
        }

        // The card of the trump under the deck is a CardView without a back.
        private void ShowBack(bool shown)
        {
            if (_back && shown != _isBackShown)
            {
                _isBackShown = shown;
                _back.SetActive(shown);
            }
        }

        private void OnDestroy() => _motion.TryCancel();

        private static string Label(Rank rank) => rank switch
        {
            Rank.Six => "6",
            Rank.Seven => "7",
            Rank.Eight => "8",
            Rank.Nine => "9",
            Rank.Ten => "10",
            Rank.Jack => "J",
            Rank.Queen => "Q",
            Rank.King => "K",
            Rank.Ace => "A",
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
        };
    }
}
