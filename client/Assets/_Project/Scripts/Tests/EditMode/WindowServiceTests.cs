using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Settings;
using Durak.Client.UI.Windows;
using LitMotion;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using ILogger = UnityEngine.ILogger;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class WindowServiceTests
    {
        private const string WindowPath = "Assets/_Project/Prefabs/UI/Windows/Window_Settings.prefab";
        private const string SecondAddress = "Second";
        private const string ThrowingAddress = "Throwing";
        private const string NoFrameAddress = "NoFrame";
        private const string UnresolvableAddress = "Unresolvable";

        private Scene _preview;
        private RectTransform _root;
        private FakeSettings _settings;
        private FakeBackButton _back;
        private FakeAssetProvider _assets;
        private ScopeLifetime _lifetime;
        private ManualMotionDispatcher _motion;
        private RecordingLogHandler _log;
        private FakeAudio _audio;
        private IObjectResolver _container;
        private IWindowService _windows;

        [SetUp]
        public void SetUp()
        {
            _preview = EditorSceneManager.NewPreviewScene();
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvas, _preview);
            _root = (RectTransform)new GameObject("Windows", typeof(RectTransform)).transform;
            _root.SetParent(canvas.transform, false);

            _settings = new FakeSettings();
            _settings.Performance.Value = true;
            _back = new FakeBackButton();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindowPath);
            _assets = new FakeAssetProvider().Add(SettingsWindowRegistration.Address, prefab).Add(SecondAddress, prefab).Add(ThrowingAddress, prefab).Add(UnresolvableAddress, prefab).Add(NoFrameAddress, NoFrameTemplate());
            _lifetime = new ScopeLifetime();
            _motion = new ManualMotionDispatcher();
            _log = new RecordingLogHandler();
            _audio = new FakeAudio();
            var texts = new FakeTexts();

            var builder = new ContainerBuilder();
            builder.RegisterInstance<ISettingsModel>(_settings);
            builder.RegisterInstance<ISettingsService>(_settings);
            builder.RegisterInstance<ITexts>(texts);
            builder.RegisterInstance<ILanguageService>(texts);
            builder.RegisterInstance<IBackButton>(_back);
            builder.RegisterInstance<IAssetProvider>(_assets);
            builder.RegisterInstance<IScopeLifetime>(_lifetime);
            builder.RegisterInstance<IAudioService>(_audio);
            builder.RegisterInstance<IHapticsService>(new FakeHaptics());
            builder.RegisterInstance(_motion.Scheduler);
            builder.RegisterInstance<ILogger>(new Logger(_log));
            builder.RegisterWindowService(_root);
            builder.RegisterSettingsWindow();
            builder.RegisterWindow<ISettingsView, SettingsView, SecondPresenter>(SecondAddress);
            builder.RegisterWindow<ISettingsView, SettingsView, ThrowsOnClosePresenter>(ThrowingAddress);
            builder.RegisterWindow<ISettingsView, SettingsView, NoFramePresenter>(NoFrameAddress);
            builder.RegisterWindow<ISettingsView, SettingsView, UnresolvablePresenter>(UnresolvableAddress);
            _container = builder.Build();
            _windows = _container.Resolve<IWindowService>();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            ((IDisposable)_container).Dispose();
            EditorSceneManager.ClosePreviewScene(_preview);
        }

        [Test]
        public void OpenAsync_LoadsTheWindowOnceAndShowsTheSettings()
        {
            Open<SettingsPresenter>();
            Open<SettingsPresenter>();

            var window = SingleWindow();
            Assert.That(_assets.Loads, Is.EqualTo(new[] { SettingsWindowRegistration.Address }));
            Assert.That(window.IsShown, Is.True);
            Assert.That(window.SortingOrder, Is.EqualTo(WindowService.FirstSortingOrder));
            Assert.That(window.GetComponent<Canvas>().overrideSorting, Is.True);
            Assert.That(MusicSlider(window).value, Is.EqualTo(0.3f));
        }

        [Test]
        public void CloseButtonAndScrim_CloseTheWindow_AndReopeningShowsTheLatestSettings()
        {
            Open<SettingsPresenter>();
            var window = SingleWindow();
            var prefabSounds = new[] { window.OpenSound, window.CloseSound };
            window.transform.Find("Panel/Top/Button_Close").GetComponent<Button>().onClick.Invoke();
            Assert.That(window.IsShown, Is.False);
            var frame = new SerializedObject(window);
            frame.FindProperty("_openSound").intValue = (int)SoundId.Click;
            frame.FindProperty("_closeSound").intValue = (int)SoundId.Tab;
            frame.ApplyModifiedPropertiesWithoutUndo();

            _settings.Music.Value = 0.9f;
            Assert.That(MusicSlider(window).value, Is.EqualTo(0.3f), "a closed window stops listening");
            Open<SettingsPresenter>();
            Assert.That(window.IsShown, Is.True);
            Assert.That(MusicSlider(window).value, Is.EqualTo(0.9f));

            window.transform.Find("Scrim").GetComponent<Button>().onClick.Invoke();
            Assert.That(window.IsShown, Is.False);
            Assert.That(_assets.Loads, Has.Count.EqualTo(1));
            Assert.That(_audio.Played, Is.EqualTo(prefabSounds.Concat(new[] { SoundId.Click, SoundId.Tab })));
        }

        [Test]
        public void AWindowThatIsNotClosable_IgnoresTheScrimAndTheBackButtonUntilItIs()
        {
            Open<SettingsPresenter>();
            var window = SingleWindow();
            window.SetClosable(false);

            window.transform.Find("Scrim").GetComponent<Button>().onClick.Invoke();
            _back.Presses.OnNext(Unit.Default);
            Assert.That(window.IsShown, Is.True);
            Assert.That(window.transform.Find("Panel/Top/Button_Close").gameObject.activeSelf, Is.False);

            window.SetClosable(true);
            _back.Presses.OnNext(Unit.Default);
            Assert.That(window.IsShown, Is.False);
        }

        [Test]
        public void BackButton_ClosesTheTopWindowOnly()
        {
            Open<SettingsPresenter>();
            Open<SecondPresenter>();
            var windows = _root.GetComponentsInChildren<WindowFrame>(true);
            Assert.That(windows, Has.Length.EqualTo(2));
            Assert.That(windows[0].SortingOrder, Is.EqualTo(WindowService.FirstSortingOrder));
            Assert.That(windows[1].SortingOrder, Is.EqualTo(WindowService.FirstSortingOrder + WindowService.SortingOrderStep));
            Assert.That(windows.Select(window => window.GetComponent<Canvas>().overrideSorting), Is.All.True);

            _back.Presses.OnNext(Unit.Default);
            Assert.That(windows[1].IsShown, Is.False);
            Assert.That(windows[0].IsShown, Is.True);

            _back.Presses.OnNext(Unit.Default);
            _back.Presses.OnNext(Unit.Default);
            Assert.That(windows[0].IsShown, Is.False);
        }

        [Test]
        public void Close_HidesTheWindowOfThePresenterOnly()
        {
            Open<SettingsPresenter>();
            Open<SecondPresenter>();
            var windows = _root.GetComponentsInChildren<WindowFrame>(true);

            _windows.Close<SettingsPresenter>();
            _windows.Close<ThrowsOnClosePresenter>();

            Assert.That(windows[0].IsShown, Is.False);
            Assert.That(windows[1].IsShown, Is.True);
            Assert.That(_log.Messages, Is.Empty);
        }

        [Test]
        public void OpenAsync_ForAnUnregisteredWindow_Throws()
        {
            Assert.Throws<InvalidOperationException>(
                () => _windows.OpenAsync<UnregisteredPresenter>(CancellationToken.None).GetAwaiter().GetResult());

            Open<SettingsPresenter>();
            Assert.That(SingleWindow().IsShown, Is.True, "a failed open must not block the next one");
        }

        [Test]
        public void BackDuringALoad_ClosesTheWindowThatWasLoading()
        {
            Open<SettingsPresenter>();
            var load = _assets.Defer(SecondAddress);
            var opening = _windows.OpenAsync<SecondPresenter>(CancellationToken.None);

            _back.Presses.OnNext(Unit.Default);
            load.TrySetResult();

            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            var windows = _root.GetComponentsInChildren<WindowFrame>(true);
            Assert.That(windows[0].IsShown, Is.True, "the settings window stays open");
            Assert.That(windows[1].IsShown, Is.False);
        }

        [Test]
        public void SortingOrder_FollowsTheTopWindow_AfterAWindowBelowItCloses()
        {
            Open<SettingsPresenter>();
            Open<SecondPresenter>();
            var windows = _root.GetComponentsInChildren<WindowFrame>(true);
            windows[0].transform.Find("Scrim").GetComponent<Button>().onClick.Invoke();
            Assert.That(windows[0].IsShown, Is.False);

            Open<SettingsPresenter>();

            Assert.That(windows[0].SortingOrder, Is.EqualTo(windows[1].SortingOrder + WindowService.SortingOrderStep));
        }

        [Test]
        public void AnimatedShow_BlocksInputUntilItEnds_AndABackPressWaitsForIt()
        {
            _settings.Performance.Value = false;
            var opening = _windows.OpenAsync<SettingsPresenter>(CancellationToken.None);
            var window = SingleWindow();
            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(window.IsShown, Is.True);
            Assert.That(window.IsInteractable, Is.False);

            _back.Presses.OnNext(Unit.Default);
            _motion.Update(WindowFrame.ShowSeconds + 0.01);
            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(window.IsShown, Is.True, "the close animates after the show");

            _motion.Update(WindowFrame.HideSeconds + 0.01);
            Assert.That(window.IsShown, Is.False);
        }

        [Test]
        public void CancelledShow_LeavesTheWindowClosedAndReopenable()
        {
            _settings.Performance.Value = false;
            using var cancellation = new CancellationTokenSource();
            var opening = _windows.OpenAsync<SettingsPresenter>(cancellation.Token);

            cancellation.Cancel();

            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Canceled));
            Assert.That(SingleWindow().IsShown, Is.False);
            _settings.Performance.Value = true;
            Open<SettingsPresenter>();
            Assert.That(SingleWindow().IsShown, Is.True);
            Assert.That(SingleWindow().IsInteractable, Is.True);
        }

        [Test]
        public void ScopeEndingDuringALoad_DropsTheWindow()
        {
            var load = _assets.Defer(SettingsWindowRegistration.Address);
            var opening = _windows.OpenAsync<SettingsPresenter>(CancellationToken.None);

            _lifetime.Dispose();
            load.TrySetResult();

            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Canceled));
            Assert.That(_root.GetComponentsInChildren<WindowFrame>(true), Is.Empty);
        }

        [Test]
        public void CancelledQueuedOpen_DoesNotHoldUpTheNextOne()
        {
            var load = _assets.Defer(SettingsWindowRegistration.Address);
            var first = _windows.OpenAsync<SettingsPresenter>(CancellationToken.None);
            using var cancellation = new CancellationTokenSource();
            var queued = _windows.OpenAsync<SecondPresenter>(cancellation.Token);

            cancellation.Cancel();
            load.TrySetResult();

            Assert.That(queued.Status, Is.EqualTo(UniTaskStatus.Canceled));
            Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Open<SecondPresenter>();
            Assert.That(_root.GetComponentsInChildren<WindowFrame>(true), Has.Length.EqualTo(2));
        }

        [Test]
        public void FailedCloseByBack_IsLogged_AndTheWindowStillHides()
        {
            Open<ThrowsOnClosePresenter>();

            _back.Presses.OnNext(Unit.Default);

            Assert.That(_log.Messages, Is.EqualTo(new[] { ThrowsOnClosePresenter.Failure }));
            Assert.That(SingleWindow().IsShown, Is.False);
        }

        [Test]
        public void FailedCloseByTheCloseButton_IsLogged_AndTheWindowStillHides()
        {
            Open<ThrowsOnClosePresenter>();
            var window = SingleWindow();

            window.transform.Find("Panel/Top/Button_Close").GetComponent<Button>().onClick.Invoke();

            Assert.That(_log.Messages, Is.EqualTo(new[] { ThrowsOnClosePresenter.Failure }));
            Assert.That(window.IsShown, Is.False);
        }

        [Test]
        public void WindowThatFailsToBind_IsDestroyed()
        {
            Assert.Throws<VContainerException>(
                () => _windows.OpenAsync<UnresolvablePresenter>(CancellationToken.None).GetAwaiter().GetResult());
            Assert.Throws<InvalidOperationException>(
                () => _windows.OpenAsync<NoFramePresenter>(CancellationToken.None).GetAwaiter().GetResult());

            Assert.That(_root.childCount, Is.Zero);
        }

        [Test]
        public void TwoWindowsForOnePresenter_FailWhenTheScopeIsBuilt()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance<ISettingsModel>(_settings);
            builder.RegisterInstance<IBackButton>(_back);
            builder.RegisterInstance<IAssetProvider>(_assets);
            builder.RegisterInstance<IScopeLifetime>(new ScopeLifetime());
            builder.RegisterInstance(_motion.Scheduler);
            builder.RegisterInstance<ILogger>(new Logger(_log));
            builder.RegisterInstance<IAudioService>(_audio);
            builder.RegisterWindowService(_root);
            builder.RegisterWindow<ISettingsView, SettingsView, SecondPresenter>(SecondAddress);
            builder.RegisterWindow<SettingsView, SettingsView, SecondPresenter>(ThrowingAddress);

            var failure = Assert.Catch(() => builder.Build());

            Assert.That(Messages(failure), Has.Some.Contains(nameof(SecondPresenter) + " already has a window registered"));
        }

        [Test]
        public void SettingsWindow_ShipsInTheGroupOfTheSharedAtlas()
        {
            var addressables = AddressableAssetSettingsDefaultObject.Settings;
            var window = addressables.FindAssetEntry(AssetDatabase.AssetPathToGUID(WindowPath));
            var atlas = addressables.FindAssetEntry(AssetDatabase.AssetPathToGUID("Assets/_Project/Art/UI/UI_Common.spriteatlasv2"));

            Assert.That(window, Is.Not.Null);
            Assert.That(window.address, Is.EqualTo(SettingsWindowRegistration.Address));
            Assert.That(atlas, Is.Not.Null);
            Assert.That(atlas.parentGroup, Is.SameAs(window.parentGroup));
        }

        private void Open<TPresenter>() where TPresenter : IWindowPresenter
        {
            var opening = _windows.OpenAsync<TPresenter>(CancellationToken.None);
            Assert.That(opening.Status, Is.EqualTo(UniTaskStatus.Succeeded));
        }

        private static IEnumerable<string> Messages(Exception failure)
        {
            for (var current = failure; current != null; current = current.InnerException)
            {
                yield return current.Message;
            }
        }

        private GameObject NoFrameTemplate()
        {
            var template = new GameObject(NoFrameAddress, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(template, _preview);
            return template;
        }

        private WindowFrame SingleWindow()
        {
            var windows = _root.GetComponentsInChildren<WindowFrame>(true);
            Assert.That(windows, Has.Length.EqualTo(1));
            return windows[0];
        }

        private static Slider MusicSlider(WindowFrame window) =>
            window.transform.Find("Panel/Group_Sound/Box/Row_Music").GetComponentInChildren<Slider>();

        public sealed class SecondPresenter : IWindowPresenter
        {
            public void Open(CompositeDisposable untilClosed)
            {
            }
        }

        public sealed class ThrowsOnClosePresenter : IWindowPresenter
        {
            public const string Failure = "closing failed";

            public void Open(CompositeDisposable untilClosed) =>
                untilClosed.Add(Disposable.Create(static () => throw new InvalidOperationException(Failure)));
        }

        public interface IUnregisteredDependency
        {
        }

        public sealed class UnresolvablePresenter : IWindowPresenter
        {
            public UnresolvablePresenter(IUnregisteredDependency dependency)
            {
            }

            public void Open(CompositeDisposable untilClosed)
            {
            }
        }

        public sealed class NoFramePresenter : IWindowPresenter
        {
            public void Open(CompositeDisposable untilClosed)
            {
            }
        }

        public sealed class UnregisteredPresenter : IWindowPresenter
        {
            public void Open(CompositeDisposable untilClosed)
            {
            }
        }
    }
}
