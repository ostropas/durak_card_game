using System.Collections.Generic;
using Durak.Client.UI.Theme;
using Durak.Client.UI.Widgets;
using LitMotion;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Durak.Client.MainMenu.Home
{
    // A swipe or an arrow only reports the table it asks for: the track comes to rest when the presenter answers.
    [DisallowMultipleComponent]
    public sealed class TableCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float GlideSeconds = 0.3f;
        private const float TurningShareOfPage = 0.15f;
        private const float PullBeyondTheEnds = 0.3f;
        private const float DotWidth = 22f;
        private const float ShownDotWidth = 61f;

        [SerializeField] private RectTransform _track;
        [SerializeField] private UiButton _previous;
        [SerializeField] private UiButton _next;
        [SerializeField] private TablePage _pagePrefab;
        [SerializeField] private ThemeGraphic _dotTemplate;

        private readonly List<TablePage> _pages = new();
        private readonly List<ThemeGraphic> _dots = new();
        private readonly Subject<int> _swiped = new();

        private Observable<int> _requested;
        private MotionHandle _glide;
        private int? _finger;
        private int _count;
        private int _shown;
        private float _position;
        private float _draggedFrom;
        private float _fingerFrom;

        public Observable<int> Requested => _requested ??= Observable.Merge(
            _previous.Clicked.Select(this, static (_, carousel) => carousel._shown - 1),
            _next.Clicked.Select(this, static (_, carousel) => carousel._shown + 1),
            _swiped);

        private int Last => _count - 1;

        public TablePage PageOf(int table) => _pages[table];

        public void SetCount(int count)
        {
            for (var i = _pages.Count; i < count; i++)
            {
                AddPage(i);
                _dots.Add(Instantiate(_dotTemplate, _dotTemplate.transform.parent));
            }

            for (var i = 0; i < _pages.Count; i++)
            {
                _pages[i].gameObject.SetActive(i < count);
                _dots[i].gameObject.SetActive(i < count);
            }

            _count = count;
        }

        public void Place(int index)
        {
            Mark(index);
            Slide(index);
        }

        public void Glide(int index, IMotionScheduler scheduler)
        {
            Mark(index);
            _glide = LMotion.Create(_position, index, GlideSeconds)
                .WithEase(Ease.OutCubic)
                .WithScheduler(scheduler)
                .Bind(this, static (position, carousel) => carousel.Slide(position));
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_finger != null)
            {
                return;
            }

            _finger = eventData.pointerId;
            _glide.TryCancel();
            _draggedFrom = _position;
            _fingerFrom = PagesFromCentre(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_finger != eventData.pointerId)
            {
                return;
            }

            var wanted = _draggedFrom + _fingerFrom - PagesFromCentre(eventData);
            var within = Mathf.Clamp(wanted, 0f, Last);
            Slide(within + (wanted - within) * PullBeyondTheEnds);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_finger != eventData.pointerId)
            {
                return;
            }

            _finger = null;
            var travelled = _position - _draggedFrom;
            var step = Mathf.Abs(travelled) < TurningShareOfPage ? 0 : (int)Mathf.Sign(travelled);
            _swiped.OnNext(Mathf.Clamp(_shown + step, 0, Last));
        }

        private void AddPage(int table)
        {
            var page = Instantiate(_pagePrefab, _track);
            var place = (RectTransform)page.transform;
            place.anchorMin = new Vector2(table, 0f);
            place.anchorMax = new Vector2(table + 1f, 1f);
            page.DealHandOf(table);
            _pages.Add(page);
        }

        private void Mark(int index)
        {
            LetGo();
            _shown = index;
            _previous.gameObject.SetActive(index > 0);
            _next.gameObject.SetActive(index < Last);
            for (var i = 0; i < _count; i++)
            {
                var dot = (RectTransform)_dots[i].transform;
                dot.sizeDelta = new Vector2(i == index ? ShownDotWidth : DotWidth, dot.sizeDelta.y);
                _dots[i].SetToken(i == index ? ThemeColor.Gold : ThemeColor.Muted);
            }
        }

        private void LetGo()
        {
            _finger = null;
            _glide.TryCancel();
        }

        // Page i of the track is anchored from i to i + 1, so a position needs no width and survives a resize.
        private void Slide(float position)
        {
            _position = position;
            _track.anchorMin = new Vector2(-position, 0f);
            _track.anchorMax = new Vector2(1f - position, 1f);
        }

        private float PagesFromCentre(PointerEventData eventData)
        {
            var viewport = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position, eventData.pressEventCamera, out var point);
            return point.x / viewport.rect.width;
        }

        private void ComeToRest()
        {
            LetGo();
            Slide(_shown);
        }

        // The input module drops a finger without OnEndDrag when the app loses focus.
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ComeToRest();
            }
        }

        private void OnDisable() => ComeToRest();

        private void OnDestroy() => _swiped.Dispose();
    }
}
