using System.Collections.Generic;
using Durak.Client.Gameplay.Leave;
using Durak.Client.MainMenu.Return;
using Durak.Client.UI.Windows;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.UI;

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
