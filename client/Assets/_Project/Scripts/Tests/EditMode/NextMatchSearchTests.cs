using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Search;
using Durak.Client.Infrastructure.Localization;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.FakeTexts;

namespace Durak.Client.Tests.EditMode
{
    public sealed class NextMatchSearchTests
    {
        private FakeMatch _match;
        private FakeSearchView _view;
        private FakeSceneNavigation _navigation;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _view = new FakeSearchView();
            _navigation = new FakeSceneNavigation();
            _lifetime = new ScopeLifetime();
            var exit = new TableExit(_match, _match, new FakeWindowService(), _navigation, new Logger(new RecordingLogHandler()), _lifetime);
            new NextMatchSearchPresenter(_view, _match, exit, new FakeTexts(), _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void Search_IsShownStageByStage_AndHiddenOnceItEnds()
        {
            _match.Search.Value = NextMatchStage.Looking;
            _match.Search.Value = NextMatchStage.FoundBot;
            _match.Search.Value = NextMatchStage.NotSearching;
            _match.Search.Value = NextMatchStage.Looking;
            _match.Search.Value = NextMatchStage.FoundPlayer;

            Assert.That(
                _view.Shown,
                Is.EqualTo(new[] { "hidden", "looking", Text(TextId.Bot), "hidden", "looking", Text(TextId.Opponent) }));
        }

        [TestCase(NextMatchStage.TableClosed, TextId.TableClosed)]
        [TestCase(NextMatchStage.RatingTooLow, TextId.RatingTooLow)]
        [TestCase(NextMatchStage.NotEnoughCoins, TextId.NotEnoughGold)]
        public void Refusal_SaysWhyAndLeadsToTheMainMenu(NextMatchStage refused, TextId reason)
        {
            _match.Search.Value = NextMatchStage.Looking;

            _match.Search.Value = refused;

            Assert.That(_view.Shown[^1], Is.EqualTo($"{Text(reason)} [{Text(TextId.MainMenu)}]"));
            _view.Cancel.OnNext(Unit.Default);
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }

        [Test]
        public void Cancel_LeavesTheSearchForTheMainMenu()
        {
            _match.Search.Value = NextMatchStage.Looking;

            _view.Cancel.OnNext(Unit.Default);

            Assert.That(_match.LeavesBeforeTheDeal, Is.EqualTo(1));
            Assert.That(_navigation.Opened, Is.EqualTo(new[] { "MainMenu" }));
        }
    }
}
