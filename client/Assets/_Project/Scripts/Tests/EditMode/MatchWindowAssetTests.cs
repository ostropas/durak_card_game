using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Menu;
using Durak.Client.MainMenu.Cheats;
using Durak.Client.MainMenu.Payments;
using Durak.Client.MainMenu.Profile;
using Durak.Client.MainMenu.Return;
using Durak.Client.MainMenu.Shop;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tutorial;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.UI;
using MessageType = Durak.Contracts.MessageType;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchWindowAssetTests
    {
        private GameObject _window;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_window);

        [Test]
        public void LeaveMatchWindow_ShipsUnderItsAddress_WithBothAnswersWired()
        {
            var view = Open<LeaveMatchView>(LeaveMatchPresenter.Address);
            var clicks = new List<string>();
            using var leave = view.LeaveClicked.Subscribe(_ => clicks.Add("leave"));
            using var stay = view.StayClicked.Subscribe(_ => clicks.Add("stay"));

            Click("Button_Leave");
            Click("Button_Stay");

            Assert.That(clicks, Is.EqualTo(new[] { "leave", "stay" }));
        }

        [Test]
        public void ReturnToMatchWindow_ShipsUnderItsAddress_WithBothAnswersWired()
        {
            var view = Open<ReturnToMatchView>(ReturnToMatchPresenter.Address);
            var clicks = new List<string>();
            using var back = view.ReturnClicked.Subscribe(_ => clicks.Add("return"));
            using var leave = view.LeaveClicked.Subscribe(_ => clicks.Add("leave"));

            Click("Button_Leave");
            Click("Button_Return");

            Assert.That(clicks, Is.EqualTo(new[] { "leave", "return" }));
        }

        [Test]
        public void ProfileWindow_ShipsUnderItsAddress_WithEveryAvatarAndTheNameWired()
        {
            var view = Open<ProfileView>(ProfilePresenter.Address);
            var avatars = new List<AvatarId>();
            var saves = 0;
            var cheats = 0;
            string typed = null;
            using var chosen = view.AvatarClicked.Subscribe(avatars.Add);
            using var saved = view.SaveClicked.Subscribe(_ => saves++);
            using var cheated = view.CheatsClicked.Subscribe(_ => cheats++);
            using var changed = view.NameChanged.Subscribe(name => typed = name);

            foreach (var option in _window.GetComponentsInChildren<AvatarOption>())
            {
                option.GetComponent<Button>().onClick.Invoke();
            }

            Click("Button_Save");
            Click("Group_Cheats/Button_Cheats");
            _window.GetComponentInChildren<TMP_InputField>().text = "Alice";

            Assert.That(avatars, Is.EqualTo(Enum.GetValues(typeof(AvatarId))));
            Assert.That((saves, cheats), Is.EqualTo((1, 1)));
            Assert.That(typed, Is.EqualTo("Alice"));
        }

        [Test]
        public void CheatsWindow_ShipsUnderItsAddress_AndSendsTheCheatOfEveryButton()
        {
            var view = Open<CheatsView>(CheatsPresenter.Address);
            var api = new FakeApiClient();
            var profile = new FakeProfileModel(new PlayerProfile("Guest 7", AvatarId.Lady, 1040));
            using var lifetime = new ScopeLifetime();
            using var cheats = new CheatService(api, new FakeGuestAccount(), new FakeProfileStore(new ProfileChanged("Guest 7", 350, 1040, 3)), Debug.unityLogger, lifetime);
            using var untilClosed = new CompositeDisposable();
            new CheatsPresenter(view, cheats, profile).Open(untilClosed);

            Click("Buttons/Button_Coins");
            Click("Buttons/Button_Crystals");
            Click("Buttons/Row_Rating/Button_RatingUp");
            Click("Buttons/Row_Rating/Button_RatingDown");
            profile.Value.Value = new PlayerProfile("Guest 7", AvatarId.Lady, 60);
            Click("Buttons/Row_Rating/Button_RatingDown");

            Assert.That(
                api.Cheats.Select(static cheat => (cheat.Coins, cheat.Crystals, cheat.Rating)),
                Is.EqualTo(new (int, int, int?)[] { (10_000, 0, null), (0, 1_000, null), (0, 0, 1140), (0, 0, 940), (0, 0, 0) }));
        }

        [Test]
        public void CheatsWindow_ResetsOnlyOnTheSecondTapInARow()
        {
            var view = Open<CheatsView>(CheatsPresenter.Address);
            var account = new FakeGuestAccount();
            var profile = new FakeProfileModel(new PlayerProfile("Guest 7", AvatarId.Lady, 1040));
            using var lifetime = new ScopeLifetime();
            using var cheats = new CheatService(new FakeApiClient(), account, new FakeProfileStore(new ProfileChanged("Guest 7", 350, 1040, 3)), Debug.unityLogger, lifetime);
            var presenter = new CheatsPresenter(view, cheats, profile);
            var label = _window.transform.Find("Panel/Buttons/Button_Reset/Label").GetComponent<TMP_Text>();
            var firstOpening = new CompositeDisposable();
            presenter.Open(firstOpening);
            var unasked = label.text;

            Click("Buttons/Button_Reset");
            Assert.That(label.text, Is.Not.EqualTo(unasked));
            Click("Buttons/Row_Rating/Button_RatingDown");
            Assert.That(label.text, Is.EqualTo(unasked));
            Click("Buttons/Button_Reset");
            firstOpening.Dispose();
            using var secondOpening = new CompositeDisposable();
            presenter.Open(secondOpening);
            Click("Buttons/Button_Reset");
            Assert.That(account.IsSignedOut, Is.False);

            Click("Buttons/Button_Reset");
            Assert.That(account.IsSignedOut, Is.True);
        }

        [Test]
        public void LookWindow_ShipsUnderItsAddress_WithItsButtonAndEveryCardBackWired()
        {
            var view = Open<LookView>(LookPresenter.Address);
            var clicks = 0;
            using var action = view.ActionClicked.Subscribe(_ => clicks++);
            var pictures = ShopGoods.Pictures();
            var emerald = pictures.Get(LookId.EmeraldBack).Picture;
            var backs = _window.GetComponentsInChildren<Image>(true).Where(image => image.sprite == emerald).ToArray();

            Click("Button_Action");
            view.ShowLook("Frost", LookKind.CardBack, pictures.Get(LookId.FrostBack).Picture);

            Assert.That(clicks, Is.EqualTo(1));
            Assert.That(backs, Has.Length.EqualTo(7), "Five backs show a card back, two lie on a felt");
            Assert.That(backs.Select(back => back.sprite), Is.All.SameAs(pictures.Get(LookId.FrostBack).Picture));
        }

        [Test]
        public void TestPaymentWindow_ShipsUnderItsAddress_WithBothAnswersWired()
        {
            var view = Open<TestPaymentView>(TestPaymentPresenter.Address);
            var clicks = new List<string>();
            using var pay = view.PayClicked.Subscribe(_ => clicks.Add("pay"));
            using var cancel = view.CancelClicked.Subscribe(_ => clicks.Add("cancel"));

            Click("Button_Pay");
            Click("Button_Cancel");

            Assert.That(clicks, Is.EqualTo(new[] { "pay", "cancel" }));
        }

        [Test]
        public void PaymentWindow_ShipsUnderItsAddress_WithItsButtonWired()
        {
            var view = Open<PaymentView>(PaymentPresenter.Address);
            var clicks = 0;
            using var ok = view.OkClicked.Subscribe(_ => clicks++);

            Click("Button_Ok");

            Assert.That(clicks, Is.EqualTo(1));
        }

        [Test]
        public void MatchMenuWindow_HasNoWayToTheMenuWhileTheTutorialRuns()
        {
            var view = Open<MatchMenuView>(MatchMenuPresenter.Address);
            var match = new FakeMatch();
            var client = new FakeRealtimeClient();
            var settings = new FakeSettings();
            var texts = new FakeTexts();
            using var lifetime = new ScopeLifetime();
            using var tutorial = new TutorialModel(client, lifetime);
            using var untilClosed = new CompositeDisposable();
            tutorial.Initialize();
            client.Receive(MessageType.MatchFound, new MatchFound(Guid.NewGuid(), Matches.Seats(againstBot: true), IsTutorial: true));
            var exit = new TableExit(match, match, new FakeWindowService(), new FakeSceneNavigation(), Debug.unityLogger, lifetime);
            var leave = _window.transform.Find("Panel/Button_MainMenu").gameObject;

            new MatchMenuPresenter(view, settings, settings, texts, texts, exit, tutorial).Open(untilClosed);
            Assert.That(leave.activeSelf, Is.False);
            client.Receive(MessageType.MatchEnded, new MatchEnded(Guid.NewGuid(), 0, 10));

            Assert.That(leave.activeSelf, Is.True);
        }

        [TestCase(499, "Small")]
        [TestCase(500, "Medium")]
        [TestCase(999, "Medium")]
        [TestCase(1000, "Large")]
        public void ThePileOfCrystals_GrowsWithTheirNumber(int crystals, string expected)
        {
            var view = Open<TestPaymentView>(TestPaymentPresenter.Address);

            view.Show(crystals, string.Empty, string.Empty, string.Empty);

            var pile = _window.GetComponentInChildren<CrystalPile>(true).transform;
            Assert.That(pile.Cast<Transform>().Where(size => size.gameObject.activeSelf).Select(size => size.name), Is.EqualTo(new[] { expected }));
        }

        private TView Open<TView>(string address) where TView : Component
        {
            var addressables = AddressableAssetSettingsDefaultObject.Settings;
            var path = $"Assets/_Project/Prefabs/UI/Windows/{address}.prefab";
            var entry = addressables.FindAssetEntry(AssetDatabase.AssetPathToGUID(path));
            var atlas = addressables.FindAssetEntry(AssetDatabase.AssetPathToGUID("Assets/_Project/Art/UI/UI_Common.spriteatlasv2"));
            Assert.That(entry, Is.Not.Null, $"{path} has no Addressables entry");
            Assert.That(entry.address, Is.EqualTo(address));
            Assert.That(entry.parentGroup, Is.SameAs(atlas.parentGroup));

            _window = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            Assert.That(_window.GetComponent<WindowFrame>(), Is.Not.Null);
            return _window.GetComponent<TView>();
        }

        private void Click(string button) => _window.transform.Find($"Panel/{button}").GetComponent<Button>().onClick.Invoke();
    }
}
