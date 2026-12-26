using System.Collections.Generic;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Settings;
using Durak.Contracts;
using LitMotion;
using R3;
using UnityEngine;
using VContainer;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardPool : MonoBehaviour
    {
        private static readonly CardArea[] AreasBackToFront = { CardArea.Table, CardArea.Hand };

        [SerializeField] private CardView _prefab;

        private readonly Dictionary<CardArea, Layout> _layouts = new();
        private readonly Dictionary<Card, CardView> _inPlay = new();
        private readonly HashSet<Card> _unclaimed = new();
        private readonly List<CardView> _leaving = new();
        private readonly Stack<CardView> _free = new();
        private readonly Subject<CardView> _tapped = new();
        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private bool _isChanged;

        private float FlightSeconds => _settings.PerformanceMode.CurrentValue ? 0f : (float)MatchFrames.Flight.TotalSeconds;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public Observable<Card> TappedIn(CardArea area) =>
            _tapped.Where(area, static (view, area) => view.Area == area).Select(static view => view.Card);

        public void Lay(CardArea area, Transform space, IReadOnlyList<CardPlace> places, Transform from, Transform to)
        {
            _layouts[area] = new Layout(space, places, from, to);
            _isChanged = true;
        }

        private void LateUpdate()
        {
            if (_isChanged)
            {
                _isChanged = false;
                LayCards();
            }

            ReturnArrived();
        }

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
                    if (!_inPlay.TryGetValue(place.Card, out var view))
                    {
                        view = Rent();
                        view.Place(layout.From ? PointOf(layout.From, Vector2.zero) : position, place.Width);
                        _inPlay.Add(place.Card, view);
                    }

                    view.Show(place.Card, area, place.IsDimmed, place.IsHighlighted);
                    view.transform.SetSiblingIndex(order++);
                    view.MoveTo(position, place.Width, FlightSeconds, _scheduler);
                }
            }

            foreach (var card in _unclaimed)
            {
                _inPlay.Remove(card, out var view);
                var exit = _layouts[view.Area].To;
                if (!exit)
                {
                    Return(view);
                    continue;
                }

                view.MoveTo(PointOf(exit, Vector2.zero), view.Width, FlightSeconds, _scheduler);
                _leaving.Add(view);
            }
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
            view.gameObject.SetActive(false);
            _free.Push(view);
        }

        private CardView Rent()
        {
            if (!_free.TryPop(out var view))
            {
                view = Instantiate(_prefab, transform);
                view.Tapped.Subscribe(_tapped, static (tapped, all) => all.OnNext(tapped)).AddTo(this);
            }

            view.gameObject.SetActive(true);
            return view;
        }

        private Vector2 PointOf(Transform space, Vector2 position) => transform.InverseTransformPoint(space.TransformPoint(position));

        private void OnDestroy() => _tapped.Dispose();

        private sealed class Layout
        {
            public Layout(Transform space, IReadOnlyList<CardPlace> places, Transform from, Transform to)
            {
                Space = space;
                Places = places;
                From = from;
                To = to;
            }

            public Transform Space { get; }
            public IReadOnlyList<CardPlace> Places { get; }
            public Transform From { get; }
            public Transform To { get; }
        }
    }
}
