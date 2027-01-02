using System.Collections.Generic;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Settings;
using Durak.Contracts;
using LitMotion;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using VContainer;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardPool : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private static readonly CardArea[] AreasBackToFront = { CardArea.Table, CardArea.Hand };

        [SerializeField] private CardView _prefab;

        private readonly Dictionary<CardArea, Layout> _layouts = new();
        private readonly Dictionary<Card, CardView> _inPlay = new();
        private readonly HashSet<Card> _unclaimed = new();
        private readonly List<CardView> _leaving = new();
        private readonly List<CardView> _raised = new();
        private readonly Stack<CardView> _free = new();
        private readonly CardFingers _fingers = new();
        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private Sprite _cardBack;
        private CardView _carriedWhenLaid;
        private bool _isChanged;

        public Observable<Card> Tapped => _fingers.Tapped;
        public Observable<Card> PickedUp => _fingers.PickedUp;
        public Observable<Card> PutBack => _fingers.PutBack;
        public Observable<CardDrop> Dropped => _fingers.Dropped.Select(
            this,
            static (drop, pool) => new CardDrop(drop.View.Card, pool.TableCardUnder(drop.View), drop.Reach == SwipeReach.Table));

        private float FlightSeconds => _settings.PerformanceMode.CurrentValue ? 0f : (float)MatchFrames.Flight.TotalSeconds;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public CardView ViewOrNull(Card card) => _inPlay.GetValueOrDefault(card);

        public void SetCardBack(Sprite cardBack)
        {
            _cardBack = cardBack;
            foreach (var view in _inPlay.Values)
            {
                view.SetCardBack(cardBack);
            }
        }

        public void Lay(CardArea area, Transform space, IReadOnlyList<CardPlace> places, Transform from, Transform to, Vector2? freePlace = null)
        {
            _layouts[area] = new Layout(space, places, from, to, freePlace);
            _isChanged = true;
        }

        public void TakeFromFingers() => _fingers.TakeAllAway();

        public void OnPointerDown(PointerEventData finger)
        {
            var pressed = finger.pointerPressRaycast.gameObject;
            var view = pressed ? pressed.GetComponentInParent<CardView>() : null;
            if (view)
            {
                _fingers.Press(finger.pointerId, view, PointOf(finger));
            }
        }

        public void OnDrag(PointerEventData finger) => _fingers.Move(finger.pointerId, PointOf(finger), Time.unscaledTime);

        public void OnPointerUp(PointerEventData finger)
        {
            _isChanged = true;
            if (IsCancelled(finger))
            {
                _fingers.TakeAway(finger.pointerId);
                return;
            }

            _fingers.Release(finger.pointerId, PointOf(finger), Time.unscaledTime);
        }

        private void LateUpdate()
        {
            if (_isChanged || _carriedWhenLaid != _fingers.Carried)
            {
                _isChanged = false;
                _carriedWhenLaid = _fingers.Carried;
                LayCards();
            }

            ReturnArrived();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _fingers.TakeAllAway();
            }
        }

        // Android takes a touch away for its own gestures and for a call: the player didn't let the card go.
        private static bool IsCancelled(PointerEventData finger) =>
            finger is ExtendedPointerEventData { control: { parent: TouchControl touch } } && touch.phase.ReadValue() == TouchPhase.Canceled;

        private Card TableCardUnder(CardView dropped)
        {
            CardView closest = null;
            var freePlace = FreePlaceOnTable();
            foreach (var view in _inPlay.Values)
            {
                if (view.Area == CardArea.Table && dropped.LiesOn(view, freePlace) && (!closest || dropped.DistanceTo(view) < dropped.DistanceTo(closest)))
                {
                    closest = view;
                }
            }

            return closest ? closest.Card : null;
        }

        private Vector2? FreePlaceOnTable() =>
            _layouts.TryGetValue(CardArea.Table, out var table) && table.FreePlace is { } place ? PointOf(table.Space, place) : null;

        private void LayCards()
        {
            _unclaimed.Clear();
            foreach (var card in _inPlay.Keys)
            {
                _unclaimed.Add(card);
            }

            var order = 0;
            foreach (var area in AreasBackToFront)
            {
                if (!_layouts.TryGetValue(area, out var layout))
                {
                    continue;
                }

                for (var i = 0; i < layout.Places.Count; i++)
                {
                    var place = layout.Places[i];
                    _unclaimed.Remove(place.Card);
                    var position = PointOf(layout.Space, place.Position);
                    var isNew = !_inPlay.TryGetValue(place.Card, out var view);
                    if (isNew)
                    {
                        view = Rent();
                        Enter(view, layout, place, position);
                        _inPlay.Add(place.Card, view);
                    }

                    var changesArea = isNew || view.Area != area;
                    var staysOut = !changesArea && IsOutOfHand(view, place);
                    if (staysOut || (area == CardArea.Table && changesArea))
                    {
                        _raised.Add(view);
                    }

                    view.Show(place, area);
                    view.transform.SetSiblingIndex(order++);
                    if (staysOut)
                    {
                        continue;
                    }

                    if (changesArea)
                    {
                        _fingers.Forget(view);
                        view.FlyTo(position, place.Width, place.TiltDegrees, FlightSeconds, isNew ? place.EntersAfterSeconds : 0f, _scheduler);
                    }
                    else
                    {
                        view.SlideTo(position, place.Width, place.TiltDegrees, FlightSeconds, _scheduler);
                    }
                }
            }

            RaiseAboveTheHand();

            foreach (var card in _unclaimed)
            {
                _inPlay.Remove(card, out var view);
                var exit = _layouts[view.Area].To;
                if (!exit)
                {
                    Return(view);
                    continue;
                }

                view.FlyTo(PointOf(exit, Vector2.zero), WidthOf(exit, view.Width), TiltOf(exit), FlightSeconds, 0f, _scheduler);
                _leaving.Add(view);
            }
        }

        private bool IsOutOfHand(CardView view, CardPlace place) => view.IsPickedUp && (place.IsPlayed || view == _fingers.Carried);

        private void RaiseAboveTheHand()
        {
            foreach (var view in _raised)
            {
                view.transform.SetAsLastSibling();
            }

            _raised.Clear();
        }

        private void Enter(CardView view, Layout layout, CardPlace place, Vector2 position)
        {
            if (layout.From)
            {
                view.PlaceFaceDown(PointOf(layout.From, Vector2.zero), WidthOf(layout.From, place.Width));
                return;
            }

            view.Place(position, place.Width, place.TiltDegrees);
        }

        private void ReturnArrived()
        {
            for (var i = _leaving.Count - 1; i >= 0; i--)
            {
                var view = _leaving[i];
                if (view.IsMoving)
                {
                    continue;
                }

                Return(view);
                _leaving.RemoveAt(i);
            }
        }

        private void Return(CardView view)
        {
            _fingers.Forget(view);
            view.gameObject.SetActive(false);
            _free.Push(view);
        }

        private CardView Rent()
        {
            if (!_free.TryPop(out var view))
            {
                view = Instantiate(_prefab, transform);
            }

            view.SetCardBack(_cardBack);
            view.gameObject.SetActive(true);
            return view;
        }

        private Vector2 PointOf(Transform space, Vector2 position) => transform.InverseTransformPoint(space.TransformPoint(position));

        private Vector2 PointOf(PointerEventData finger)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, finger.position, finger.pressEventCamera, out var point);
            return point;
        }

        // A pile is as wide as its card. A place without a size, such as the opponent's fan, leaves the card as it is.
        private float WidthOf(Transform pile, float otherwise)
        {
            var width = ((RectTransform)pile).rect.width;
            return width > 0f ? transform.InverseTransformVector(pile.TransformVector(width, 0f, 0f)).magnitude : otherwise;
        }

        private float TiltOf(Transform pile) => Mathf.DeltaAngle(transform.eulerAngles.z, pile.eulerAngles.z);

        private void OnDestroy() => _fingers.Dispose();

        private sealed class Layout
        {
            public Layout(Transform space, IReadOnlyList<CardPlace> places, Transform from, Transform to, Vector2? freePlace)
            {
                Space = space;
                Places = places;
                From = from;
                To = to;
                FreePlace = freePlace;
            }

            public Transform Space { get; }
            public IReadOnlyList<CardPlace> Places { get; }
            public Transform From { get; }
            public Transform To { get; }
            public Vector2? FreePlace { get; }
        }
    }
}
