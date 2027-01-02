using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay;
using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Connection;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Menu;
using Durak.Client.Gameplay.Opponent;
using Durak.Client.Gameplay.Result;
using Durak.Client.Gameplay.Search;
using Durak.Client.Gameplay.Table;
using Durak.Client.Gameplay.TurnTimer;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.Root.Looks;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tutorial;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using LitMotion;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class GameplayInstallerTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";

        private Scene _preview;
        private FakeProfileModel _profile;
        private LookPictures _pictures;

        [SetUp]
        public void SetUp()
        {
            _preview = EditorSceneManager.NewPreviewScene();
            _profile = new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 1200));
            _pictures = ShopGoods.Pictures();
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(_preview);

        [Test]
        public void InstallGameplay_InitializesAPresenterForEveryViewOfTheScene()
        {
            var errors = new List<Exception>();

            using var container = Install(CopyCanvas(), errors.Add);

            Assert.That(errors, Is.Empty);
            var entryPoints = container.Resolve<IReadOnlyList<IInitializable>>();
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<OpponentPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<DeckPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<TablePresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<HandPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<ActionBarPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<TurnTimerPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<ResultPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<NextMatchSearchPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<ConnectionOverlayPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<MatchMenuOpener>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<CardBackPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<FeltPresenter>());
            Assert.That(entryPoints, Has.Exactly(1).InstanceOf<TutorialPresenter>());
            Assert.That(container.Resolve<IReadOnlyList<IAsyncStartable>>(), Has.Exactly(1).InstanceOf<MatchSounds>());
            Assert.That(container.Resolve<IMatchModel>(), Is.SameAs(entryPoints.OfType<MatchService>().Single()));
            Assert.That(container.Resolve<IMatchService>(), Is.SameAs(container.Resolve<IMatchModel>()));
            Assert.That(container.Resolve<CardPlay>(), Is.SameAs(entryPoints.OfType<CardPlay>().Single()));
            Assert.That(container.Resolve<TutorialGuide>(), Is.SameAs(entryPoints.OfType<TutorialGuide>().Single()));
            Assert.That(container.Resolve<TableExit>(), Is.SameAs(container.Resolve<TableExit>()));
        }

        [Test]
        public void GameplayScope_PlaysAPlaylistOfAddressableTracks()
        {
            WithGameplayScene(scene =>
            {
                var scope = scene.GetRootGameObjects().Select(root => root.GetComponent<GameplayLifetimeScope>()).Single(found => found);
                var playlist = (MusicPlaylist)new SerializedObject(scope).FindProperty("_music").objectReferenceValue;

                Assert.That(playlist, Is.Not.Null);
                Assert.That(playlist.Tracks, Is.Not.Empty);
                var addressables = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
                foreach (var track in playlist.Tracks)
                {
                    Assert.That(addressables.FindAssetEntry(track.AssetGUID), Is.Not.Null, track.AssetGUID);
                }
            });
        }

        [Test]
        public void EveryCardBackAndTheFeltOfTheTable_FollowTheProfile()
        {
            var canvas = CopyCanvas();
            using var container = Install(canvas, static exception => throw exception);
            var emerald = _pictures.Get(LookId.EmeraldBack).Picture;
            var backs = canvas.GetComponentsInChildren<Image>(true).Where(image => image.sprite == emerald).ToArray();
            Assert.That(backs, Has.Length.GreaterThan(1));

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200, LookId.WalnutBack, LookId.NavyFelt);

            var walnut = _pictures.Get(LookId.WalnutBack).Picture;
            Assert.That(backs.Where(back => back.sprite != walnut).Select(back => back.name), Is.Empty);
            Assert.That(canvas.GetComponentInChildren<FeltView>(true).GetComponent<RawImage>().texture, Is.SameAs(Texture2D.grayTexture));
        }

        private IObjectResolver Install(GameObject canvas, Action<Exception> onError)
        {
            var builder = new ContainerBuilder();
            builder.RegisterEntryPointExceptionHandler(onError);
            builder.RegisterInstance<IRealtimeClient>(new FakeRealtimeClient());
            builder.RegisterEntryPoint<TutorialModel>().AsSelf();
            builder.RegisterInstance<IConnectionStatusModel>(new FakeConnectionStatus(ConnectionStatus.Connected));
            builder.RegisterInstance<ISceneNavigation>(new FakeSceneNavigation());
            builder.RegisterInstance<ILogger>(new Logger(new RecordingLogHandler()));
            builder.RegisterInstance<IScopeLifetime>(new ScopeLifetime());
            builder.RegisterInstance<ITexts>(new FakeTexts());
            builder.RegisterInstance<IProfileModel>(_profile);
            var settings = new FakeSettings();
            builder.RegisterInstance<ISettingsModel>(settings);
            builder.RegisterInstance<ISettingsService>(settings);
            builder.RegisterInstance<IBackButton>(new FakeBackButton());
            builder.RegisterInstance<IAssetProvider>(new FakeAssetProvider()
                .Add(_pictures.Get(LookId.GreenFelt).FeltAddress, Texture2D.blackTexture)
                .Add(_pictures.Get(LookId.NavyFelt).FeltAddress, Texture2D.grayTexture));
            builder.RegisterInstance<IAudioService>(new FakeAudio());
            builder.RegisterInstance<ISoundBank>(new FakeSoundBank());
            builder.RegisterInstance<TimeProvider>(new FakeTimeProvider());
            builder.RegisterInstance<FrameProvider>(new FakeFrameProvider());
            builder.RegisterInstance(new ManualMotionDispatcher().Scheduler);
            builder.InstallGameplay(
                canvas.GetComponentInChildren<OpponentView>(true),
                canvas.GetComponentInChildren<DeckView>(true),
                canvas.GetComponentInChildren<TableView>(true),
                canvas.GetComponentInChildren<HandView>(true),
                canvas.GetComponentInChildren<ActionBarView>(true),
                canvas.GetComponentInChildren<TurnTimerView>(true),
                canvas.GetComponentInChildren<ResultView>(true),
                canvas.GetComponentInChildren<SearchView>(true),
                canvas.GetComponentInChildren<ConnectionOverlay>(true),
                canvas.transform.Find("SafeArea/Button_Menu").GetComponent<UiButton>(),
                (RectTransform)canvas.transform.Find("Windows"),
                canvas.GetComponentInChildren<CardPool>(true),
                _pictures,
                canvas.GetComponentInChildren<FeltView>(true),
                canvas.GetComponentInChildren<TutorialView>(true));
            return builder.Build();
        }

        // A copy in a preview scene, so painting it never dirties the scene the Editor has open.
        private GameObject CopyCanvas()
        {
            GameObject canvas = null;
            WithGameplayScene(scene =>
            {
                canvas = Object.Instantiate(scene.GetRootGameObjects().First(root => root.GetComponent<Canvas>()));
                SceneManager.MoveGameObjectToScene(canvas, _preview);
            });
            return canvas;
        }

        private static void WithGameplayScene(Action<Scene> inspect)
        {
            var wasLoaded = SceneManager.GetSceneByPath(ScenePath).isLoaded;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                inspect(scene);
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
