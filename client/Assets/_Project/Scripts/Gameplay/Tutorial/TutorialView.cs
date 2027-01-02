using System;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Tutorial;
using Durak.Contracts;
using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using VContainer;

namespace Durak.Client.Gameplay.Tutorial
{
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class TutorialView : MonoBehaviour, ITutorialView
    {
        private const float FadeSeconds = 0.2f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private TutorialMessage _message;

        [Header("Explanations")]
        [SerializeField] private SpotlightView _spotlight;
        [SerializeField] private RectTransform _hand;
        [SerializeField] private RectTransform _deck;
        [SerializeField] private RectTransform _emptyDeck;

        [Header("Moves with a card")]
        [SerializeField] private CardPool _cards;
        [SerializeField] private CardFaces _faces;
        [SerializeField] private MoveDemonstration _demonstration;
        [SerializeField] private TargetFrame _cardFrame;
        [SerializeField] private TargetFrame _beatenCardFrame;
        [SerializeField] private RectTransform _emptyTable;
        [SerializeField] private RectTransform _besideTheCards;
        [SerializeField] private RectTransform _transferPlace;

        [Header("The button")]
        [SerializeField] private RectTransform _action;
        [SerializeField] private TargetFrame _actionFrame;
        [SerializeField] private TapFinger _finger;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _fade;
        private TutorialHint _hint;
        private bool _isMoveShown;

        public Observable<Unit> NextClicked => _message.NextClicked;

        private bool IsAnimated => !_settings.PerformanceMode.CurrentValue;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void Show(TutorialHint hint, string title, string body, string whatToDo)
        {
            PutAway();
            _hint = hint;
            _message.Show(title, body, whatToDo, hint.IsExplanation);
            Appear();
            if (hint.IsExplanation)
            {
                Light(PartExplainedBy(hint.Step));
                return;
            }

            if (hint.MoveOrNull == null)
            {
                PointAtTheAction();
            }
        }

        public void Hide()
        {
            PutAway();
            gameObject.SetActive(false);
        }

        // The card pool lays the cards out late in the frame, and the player can pick the card up and put it back at any time.
        private void LateUpdate()
        {
            if (_hint?.MoveOrNull is not { } move)
            {
                return;
            }

            var card = _cards.ViewOrNull(move.Card);
            var place = PlaceOfOrNull(move);
            var isShown = card && !card.IsPickedUp && place;
            if (isShown == _isMoveShown)
            {
                return;
            }

            if (isShown)
            {
                Demonstrate(move, (RectTransform)card.transform, place);
                return;
            }

            StopDemonstrating();
        }

        private void Appear()
        {
            if (gameObject.activeSelf)
            {
                return;
            }

            gameObject.SetActive(true);
            if (IsAnimated)
            {
                _fade = LMotion.Create(0f, 1f, FadeSeconds).WithEase(Ease.OutQuad).WithScheduler(_scheduler).BindToAlpha(_group);
            }
        }

        private void PutAway()
        {
            _hint = null;
            _fade.TryComplete();
            _spotlight.Hide();
            _actionFrame.Hide();
            _finger.Hide();
            StopDemonstrating();
        }

        private void Light(RectTransform part)
        {
            _spotlight.Show(part, isTargetTouchable: false);
            if (IsAnimated)
            {
                _spotlight.Pulse(_scheduler);
            }
        }

        private void PointAtTheAction()
        {
            _finger.Show();
            Frame(_actionFrame, _action);
            if (IsAnimated)
            {
                _finger.Tap(_scheduler);
            }
        }

        private void Demonstrate(MatchAction move, RectTransform card, RectTransform place)
        {
            _isMoveShown = true;
            Frame(_cardFrame, card);
            if (move.Kind == MatchActionKind.Defend)
            {
                Frame(_beatenCardFrame, place);
            }

            _demonstration.Show(_faces.Get(move.Card), card, place);
            if (IsAnimated)
            {
                _demonstration.Repeat(_scheduler);
            }
        }

        private void StopDemonstrating()
        {
            _isMoveShown = false;
            _demonstration.Hide();
            _cardFrame.Hide();
            _beatenCardFrame.Hide();
        }

        private void Frame(TargetFrame frame, RectTransform target)
        {
            frame.Show(target);
            if (IsAnimated)
            {
                frame.Pulse(_scheduler);
            }
        }

        private RectTransform PartExplainedBy(TutorialStep step) => step switch
        {
            TutorialStep.Goal or TutorialStep.FreePlay => _hand,
            TutorialStep.Trump or TutorialStep.Draw => _deck,
            TutorialStep.EmptyDeck => _emptyDeck,
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, null)
        };

        private RectTransform PlaceOfOrNull(MatchAction move)
        {
            switch (move.Kind)
            {
                case MatchActionKind.Defend:
                    var beaten = _cards.ViewOrNull(move.AttackCard);
                    return beaten ? (RectTransform)beaten.transform : null;
                case MatchActionKind.Transfer:
                    return _transferPlace;
                default:
                    return _hint.Step == TutorialStep.Attack ? _emptyTable : _besideTheCards;
            }
        }

        private void OnDestroy() => _fade.TryCancel();

        private void Reset() => _group = GetComponent<CanvasGroup>();
    }
}
