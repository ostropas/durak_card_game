using System;
using System.Collections.Generic;
using Durak.Client.Gameplay.Leave;
using Durak.Client.MainMenu.Profile;
using Durak.Client.MainMenu.Return;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.UI;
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
            string typed = null;
            using var chosen = view.AvatarClicked.Subscribe(avatars.Add);
            using var saved = view.SaveClicked.Subscribe(_ => saves++);
            using var changed = view.NameChanged.Subscribe(name => typed = name);

            foreach (var option in _window.GetComponentsInChildren<AvatarOption>())
            {
                option.GetComponent<Button>().onClick.Invoke();
            }

            Click("Button_Save");
            _window.GetComponentInChildren<TMP_InputField>().text = "Alice";

            Assert.That(avatars, Is.EqualTo(Enum.GetValues(typeof(AvatarId))));
            Assert.That(saves, Is.EqualTo(1));
            Assert.That(typed, Is.EqualTo("Alice"));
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
