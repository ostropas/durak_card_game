using System.Collections.Generic;
using Durak.Client.UI.Theme;
using Durak.Client.UI.Widgets;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Durak.Client.Tests.EditMode
{
    public sealed class WidgetTests
    {
        private const string WidgetFolder = "Assets/_Project/Prefabs/UI/Widgets/";

        private readonly List<GameObject> _spawned = new();
        private readonly CompositeDisposable _subscriptions = new();

        [TearDown]
        public void TearDown()
        {
            _subscriptions.Clear();
            foreach (var spawned in _spawned)
            {
                Object.DestroyImmediate(spawned);
            }

            _spawned.Clear();
        }

        [Test]
        public void Badge_SetCountZero_HidesBadge()
        {
            var badge = Spawn<Badge>("Badge");

            badge.SetCount(5);
            badge.SetCount(0);

            Assert.That(badge.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Badge_SetCount_ShowsTheCount()
        {
            var badge = Spawn<Badge>("Badge");
            badge.SetCount(0);

            badge.SetCount(7);

            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(TextOf(badge.transform), Is.EqualTo("7"));
        }

        [Test]
        public void Badge_SetCountAboveNinetyNine_ShowsOverflow()
        {
            var badge = Spawn<Badge>("Badge");

            badge.SetCount(150);

            Assert.That(TextOf(badge.transform), Is.EqualTo("99+"));
        }

        [TestCase(0, "0")]
        [TestCase(999, "999")]
        [TestCase(2350, "2 350")]
        [TestCase(1234567, "1 234 567")]
        public void AmountFormat_Grouped_SeparatesThousandsWithSpaces(long amount, string expected)
        {
            Assert.That(AmountFormat.Grouped(amount), Is.EqualTo(expected));
        }

        [Test]
        public void CurrencyPill_SetAmount_ShowsGroupedAmount()
        {
            var pill = Spawn<CurrencyPill>("CurrencyPill");

            pill.SetAmount(48210);

            Assert.That(pill.transform.Find("Amount").GetComponent<TMP_Text>().text, Is.EqualTo("48 210"));
        }

        [Test]
        public void CurrencyPill_PlusTapped_RaisesAddClicked()
        {
            var pill = Spawn<CurrencyPill>("CurrencyPill");
            var clicks = 0;
            pill.AddClicked.Subscribe(_ => clicks++).AddTo(_subscriptions);

            pill.GetComponentInChildren<Button>().onClick.Invoke();

            Assert.That(clicks, Is.EqualTo(1));
        }

        [TestCase(0.25f, 0.25f)]
        [TestCase(1.5f, 1f)]
        [TestCase(-0.5f, 0f)]
        public void ProgressBar_SetProgress_StretchesFillClamped(float progress, float expected)
        {
            var bar = Spawn<ProgressBar>("ProgressBar");

            bar.SetProgress(progress);

            Assert.That(((RectTransform)bar.transform.Find("Fill")).anchorMax.x, Is.EqualTo(expected));
        }

        [Test]
        public void PlayerHeader_SetLevel_ShowsLevelAndProgress()
        {
            var header = Spawn<PlayerHeader>("PlayerHeader");

            header.SetName("Ace 77");
            header.SetLevel("Level 31", 0.4f);

            Assert.That(header.transform.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo("Ace 77"));
            Assert.That(header.transform.Find("LevelRow/Level").GetComponent<TMP_Text>().text, Is.EqualTo("Level 31"));
            Assert.That(((RectTransform)header.transform.Find("LevelRow/ProgressBar/Fill")).anchorMax.x, Is.EqualTo(0.4f));
        }

        [Test]
        public void TabBar_TabTapped_ReportsItsIndexWithoutSelectingIt()
        {
            var bar = Spawn<TabBar>("TabBar");
            bar.Select(0);
            var reported = new List<int>();
            bar.TabClicked.Subscribe(reported.Add).AddTo(_subscriptions);

            bar.GetComponentsInChildren<Button>()[2].onClick.Invoke();

            Assert.That(reported, Is.EqualTo(new[] { 2 }));
            Assert.That(LabelColor(bar, 2), Is.EqualTo(ThemeColorOf(ThemeColor.Muted)));
        }

        [Test]
        public void TabBar_Select_HighlightsOnlyThatTab()
        {
            var bar = Spawn<TabBar>("TabBar");

            bar.Select(0);
            bar.Select(3);

            var tabCount = bar.GetComponentsInChildren<TabButton>().Length;
            for (var i = 0; i < tabCount; i++)
            {
                var expected = i == 3 ? ThemeColor.Gold : ThemeColor.Muted;
                Assert.That(LabelColor(bar, i), Is.EqualTo(ThemeColorOf(expected)), $"tab {i}");
            }
        }

        [Test]
        public void TabBar_SetBadge_ShowsCountOnThatTab()
        {
            var bar = Spawn<TabBar>("TabBar");

            bar.SetBadge(1, 4);

            var badge = bar.GetComponentsInChildren<TabButton>()[1].GetComponentInChildren<Badge>(true);
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(TextOf(badge.transform), Is.EqualTo("4"));
        }

        [Test]
        public void UiSlider_SetValue_UpdatesLabelWithoutRaisingValueChanged()
        {
            var slider = Spawn<UiSlider>("UiSlider");
            var raised = 0;
            slider.ValueChanged.Subscribe(_ => raised++).AddTo(_subscriptions);

            slider.SetValue(0.35f);

            Assert.That(raised, Is.Zero);
            Assert.That(slider.GetComponentInChildren<Slider>().value, Is.EqualTo(0.35f));
            Assert.That(slider.transform.Find("Value").GetComponent<TMP_Text>().text, Is.EqualTo("35%"));
        }

        [Test]
        public void UiSlider_PlayerDrag_RaisesValueChanged()
        {
            var slider = Spawn<UiSlider>("UiSlider");
            slider.SetValue(0.2f);
            var values = new List<float>();
            slider.ValueChanged.Subscribe(values.Add).AddTo(_subscriptions);

            slider.GetComponentInChildren<Slider>().value = 0.8f;

            Assert.That(values, Is.EqualTo(new[] { 0.8f }));
        }

        [Test]
        public void UiSwitch_SetOn_MovesKnobWithoutRaisingChanged()
        {
            var toggle = Spawn<UiSwitch>("UiSwitch");
            var knob = (RectTransform)toggle.transform.Find("Knob");
            var offX = knob.anchoredPosition.x;
            var raised = 0;
            toggle.Changed.Subscribe(_ => raised++).AddTo(_subscriptions);

            toggle.SetOn(true, animate: false);

            Assert.That(raised, Is.Zero);
            Assert.That(toggle.GetComponent<Toggle>().isOn, Is.True);
            Assert.That(toggle.transform.Find("On").gameObject.activeSelf, Is.True);
            Assert.That(knob.anchoredPosition.x, Is.GreaterThan(offX));
        }

        [Test]
        public void UiSwitch_SetOnAnimated_SnapsWhileHidden()
        {
            var toggle = Spawn<UiSwitch>("UiSwitch");
            var knob = (RectTransform)toggle.transform.Find("Knob");
            toggle.SetOn(false, animate: false);
            var offX = knob.anchoredPosition.x;
            toggle.gameObject.SetActive(false);

            toggle.SetOn(true, animate: true);

            Assert.That(knob.anchoredPosition.x, Is.GreaterThan(offX));
        }

        [Test]
        public void ButtonFeedback_TapsOnlyWhileTheButtonIsInteractable()
        {
            var button = Spawn<UiButton>("Button_Primary");
            var feedback = button.GetComponent<ButtonFeedback>();
            var haptics = new FakeHaptics();
            feedback.Construct(new FakeAudio(), haptics);

            feedback.OnPointerClick(new PointerEventData(null));
            button.SetInteractable(false);
            feedback.OnPointerClick(new PointerEventData(null));

            Assert.That(haptics.Taps, Is.EqualTo(1));
        }

        [TestCase("Button_Primary")]
        [TestCase("Button_Secondary")]
        [TestCase("Button_Round")]
        [TestCase("Button_Close")]
        [TestCase("Button_GoldSquare")]
        [TestCase("TabButton")]
        [TestCase("UiSwitch")]
        public void TappableWidget_GivesFeedback(string prefabName)
        {
            var widget = Spawn<Selectable>(prefabName);

            Assert.That(widget, Is.Not.Null);
            Assert.That(widget.GetComponent<ButtonFeedback>(), Is.Not.Null);
        }

        [Test]
        public void UiSwitch_PlayerTap_RaisesChangedWithoutSwitchingOn()
        {
            var toggle = Spawn<UiSwitch>("UiSwitch");
            toggle.SetOn(false, animate: false);
            var values = new List<bool>();
            toggle.Changed.Subscribe(values.Add).AddTo(_subscriptions);

            toggle.GetComponent<Toggle>().isOn = true;

            Assert.That(values, Is.EqualTo(new[] { true }));
            Assert.That(toggle.transform.Find("On").gameObject.activeSelf, Is.False, "the switch waits for SetOn");
        }

        private T Spawn<T>(string prefabName) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetFolder + prefabName + ".prefab");
            Assert.That(prefab, Is.Not.Null, prefabName);
            var instance = Object.Instantiate(prefab);
            _spawned.Add(instance);
            return instance.GetComponent<T>();
        }

        private static string TextOf(Transform root) => root.GetComponentInChildren<TMP_Text>(true).text;

        private static Color LabelColor(TabBar bar, int index) =>
            bar.GetComponentsInChildren<TabButton>()[index].transform.Find("Label").GetComponent<TMP_Text>().color;

        private static Color ThemeColorOf(ThemeColor token)
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Configs/UI/UiTheme.asset");
            Assert.That(theme.TryGet(token, out var color), Is.True, token.ToString());
            return color;
        }
    }
}
