using System.Collections.Generic;
using System.Linq;
using Durak.Client.MainMenu.Home;
using Durak.Client.UI.Widgets;
using LitMotion;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TableCarouselTests
    {
        private const float Width = 1000f;
        private const int Last = 3;

        private readonly List<int> _requested = new();

        private GameObject _canvas;
        private TableCarousel _carousel;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(Width, Width);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/MainMenu/TableCarousel.prefab");
            _carousel = Object.Instantiate(prefab, _canvas.transform).GetComponent<TableCarousel>();
            var viewport = (RectTransform)_carousel.transform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.sizeDelta = Vector2.zero;
            _carousel.SetCount(Last + 1);
            _requested.Clear();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        [TestCase(-0.3f, 2, TestName = "Swiped to the left")]
        [TestCase(0.3f, 0, TestName = "Swiped to the right")]
        [TestCase(-0.05f, 1, TestName = "Let go too early")]
        public void ASwipe_AsksForTheNeighbourItWasPulledTo(float pages, int expected)
        {
            _carousel.Place(1);
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);

            Swipe(pages);

            Assert.That(_requested, Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void ASwipeBeyondTheEnds_AsksForTheEndAgain()
        {
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);

            _carousel.Place(0);
            Swipe(0.9f);
            _carousel.Place(Last);
            Swipe(-0.9f);

            Assert.That(_requested, Is.EqualTo(new[] { 0, Last }));
        }

        [TestCase(-0.3f, 2, TestName = "Swiped on during a glide")]
        [TestCase(-0.1f, 1, TestName = "Touched during a glide")]
        [TestCase(0.3f, 0, TestName = "Swiped back during a glide")]
        public void ASwipeDuringAGlide_CountsFromTheTableTheGlideLeadsTo(float pages, int expected)
        {
            var motions = new ManualMotionDispatcher();
            _carousel.Place(0);
            _carousel.Glide(1, motions.Scheduler);
            motions.Update(0.1d);
            Assert.That(MiddleOf(1), Is.GreaterThan(0.2f * Width));
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);

            Swipe(pages);

            Assert.That(_requested, Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void ASecondFinger_NeitherMovesTheTrackNorTurnsIt()
        {
            var first = new PointerEventData(null) { pointerId = 1 };
            var second = new PointerEventData(null) { pointerId = 2, position = new Vector2(0.4f * Width, 0f) };
            _carousel.Place(1);
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);
            _carousel.OnBeginDrag(first);

            _carousel.OnBeginDrag(second);
            second.position += new Vector2(0.5f * Width, 0f);
            _carousel.OnDrag(second);
            _carousel.OnEndDrag(second);
            Assert.That(MiddleOf(1), Is.EqualTo(0f).Within(1f));
            Assert.That(_requested, Is.Empty);

            first.position += new Vector2(-0.3f * Width, 0f);
            _carousel.OnDrag(first);
            Assert.That(MiddleOf(1), Is.EqualTo(-0.3f * Width).Within(1f));
            _carousel.OnEndDrag(first);
            Assert.That(_requested, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void ATurnDuringADrag_TakesTheTrackFromTheFinger()
        {
            var finger = new PointerEventData(null);
            _carousel.Place(1);
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);
            _carousel.OnBeginDrag(finger);

            _carousel.Place(2);
            finger.position += new Vector2(0.3f * Width, 0f);
            _carousel.OnDrag(finger);
            _carousel.OnEndDrag(finger);

            Assert.That(MiddleOf(2), Is.EqualTo(0f).Within(1f));
            Assert.That(_requested, Is.Empty);
        }

        [Test]
        public void TheArrows_AskForTheNeighboursAndAreHiddenAtTheEnds()
        {
            var previous = Arrow("Button_Previous");
            var next = Arrow("Button_Next");
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);
            _carousel.Place(1);
            Assert.That(previous.gameObject.activeSelf && next.gameObject.activeSelf, Is.True);

            previous.onClick.Invoke();
            next.onClick.Invoke();

            Assert.That(_requested, Is.EqualTo(new[] { 0, 2 }));
            _carousel.Place(0);
            Assert.That(previous.gameObject.activeSelf, Is.False);
            _carousel.Place(Last);
            Assert.That(previous.gameObject.activeSelf, Is.True);
            Assert.That(next.gameObject.activeSelf, Is.False);
        }

        [TestCase(1)]
        [TestCase(6)]
        public void AfterTheNumberOfTablesChanges_ThereIsAPageAndADotForEachAndTheLastEndsTheTrack(int count)
        {
            _carousel.SetCount(count);
            _carousel.Place(count - 1);

            Assert.That(_carousel.GetComponentsInChildren<TablePage>().Length, Is.EqualTo(count));
            Assert.That(_carousel.transform.Find("Dots").Cast<Transform>().Count(dot => dot.gameObject.activeSelf), Is.EqualTo(count));
            Assert.That(MiddleOf(count - 1), Is.EqualTo(0f).Within(1f));
            Assert.That(Arrow("Button_Next").gameObject.activeSelf, Is.False);
            using var subscription = _carousel.Requested.Subscribe(_requested.Add);
            Swipe(-0.9f);
            Assert.That(_requested, Is.EqualTo(new[] { count - 1 }));
        }

        [Test]
        public void Glide_BringsTheTableIntoTheMiddle()
        {
            var motions = new ManualMotionDispatcher();
            _carousel.Place(0);

            _carousel.Glide(2, motions.Scheduler);
            Assert.That(MiddleOf(2), Is.EqualTo(2f * Width).Within(1f));
            motions.Update(10d);

            Assert.That(MiddleOf(2), Is.EqualTo(0f).Within(1f));
        }

        private Button Arrow(string arrow) =>
            _carousel.GetComponentsInChildren<UiButton>(true).Single(button => button.name == arrow).GetComponent<Button>();

        private float MiddleOf(int table)
        {
            var page = (RectTransform)_carousel.PageOf(table).transform;
            return _carousel.transform.InverseTransformPoint(page.TransformPoint(page.rect.center)).x;
        }

        private void Swipe(float pages)
        {
            var finger = new PointerEventData(null);
            _carousel.OnBeginDrag(finger);
            finger.position += new Vector2(pages * Width, 0f);
            _carousel.OnDrag(finger);
            _carousel.OnEndDrag(finger);
        }
    }
}
