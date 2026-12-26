using System;
using Durak.Client.UI.Theme;
using Durak.Contracts;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardView : MonoBehaviour, IPointerClickHandler
    {
        public const float Aspect = 1.4f;

        [SerializeField] private ThemeGraphic _face;
        [SerializeField] private TMP_Text _rank;
        [SerializeField] private Image[] _suits;
        [SerializeField] private ThemeGraphic[] _ink;
        [SerializeField] private GameObject _highlight;
        [SerializeField] private SuitSprites _suitSprites;

        private readonly Subject<CardView> _tapped = new();
        private MotionHandle _motion;
        private Vector2 _from;
        private Vector2 _to;
        private float _fromWidth;

        public Observable<CardView> Tapped => _tapped;
        public Card Card { get; private set; }
        public CardArea Area { get; private set; }

        public float Width { get; private set; }

        public bool IsMoving => _motion.IsActive();

        public void Show(Card card, CardArea area, bool isDimmed, bool isHighlighted)
        {
            Area = area;
            Show(card, isDimmed);
            _highlight.SetActive(isHighlighted);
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

        public void Place(Vector2 position, float width)
        {
            _motion.TryCancel();
            _to = position;
            Width = width;
            Pose(position, width);
        }

        public void MoveTo(Vector2 position, float width, float seconds, IMotionScheduler scheduler)
        {
            if (position == _to && Mathf.Approximately(width, Width))
            {
                return;
            }

            if (seconds <= 0f)
            {
                Place(position, width);
                return;
            }

            _motion.TryCancel();
            _from = transform.localPosition;
            _fromWidth = transform.localScale.x * ((RectTransform)transform).rect.width;
            _to = position;
            Width = width;
            _motion = LMotion.Create(0f, 1f, seconds)
                .WithEase(Ease.OutCubic)
                .WithScheduler(scheduler)
                .Bind(this, static (progress, card) => card.Follow(progress));
        }

        public void OnPointerClick(PointerEventData eventData) => _tapped.OnNext(this);

        private void Follow(float progress) =>
            Pose(Vector2.LerpUnclamped(_from, _to, progress), Mathf.LerpUnclamped(_fromWidth, Width, progress));

        private void Pose(Vector2 position, float width)
        {
            transform.localPosition = position;
            transform.localScale = Vector3.one * (width / ((RectTransform)transform).rect.width);
        }

        private void OnDestroy()
        {
            _motion.TryCancel();
            _tapped.Dispose();
        }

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
