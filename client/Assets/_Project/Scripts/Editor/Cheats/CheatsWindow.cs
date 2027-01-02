using System;
using Durak.Client.Root;
using Durak.Client.Root.Player;
using R3;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Editor.Cheats
{
    public sealed class CheatsWindow : EditorWindow
    {
        private const string NotPlaying = "Start the game: cheats change the player who is signed in";

        [SerializeField] private VisualTreeAsset _layout;

        private CheatService _cheats;
        private IDisposable _stateSubscription;

        [MenuItem("Durak/Cheats")]
        private static void Open() => GetWindow<CheatsWindow>("Cheats");

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= FollowPlayMode;
            Disconnect();
        }

        private void CreateGUI()
        {
            _layout.CloneTree(rootVisualElement);
            OnClick("addCoins", () => _cheats.AddCoins(ValueOf("coins")));
            OnClick("addCrystals", () => _cheats.AddCrystals(ValueOf("crystals")));
            OnClick("setRating", () => _cheats.SetRating(ValueOf("rating")));
            OnClick("reset", ConfirmReset);

            Show(NotPlaying, enabled: false);
            if (EditorApplication.isPlaying)
            {
                Connect();
            }

            EditorApplication.playModeStateChanged += FollowPlayMode;
        }

        private void FollowPlayMode(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.EnteredPlayMode:
                    Connect();
                    break;
                case PlayModeStateChange.ExitingPlayMode:
                    Disconnect();
                    Show(NotPlaying, enabled: false);
                    break;
            }
        }

        private void Connect()
        {
            _cheats = LifetimeScope.Find<RootLifetimeScope>().Container.Resolve<CheatService>();
            _stateSubscription = _cheats.State.Subscribe(this, static (state, window) => window.Show(state.ToText(), state != CheatState.Sending));
        }

        private void Disconnect()
        {
            _stateSubscription?.Dispose();
            _stateSubscription = null;
            _cheats = null;
        }

        private void ConfirmReset()
        {
            if (EditorUtility.DisplayDialog(
                    "Reset progress",
                    "The game forgets its guest account and stops. The next start creates a new player; the old one cannot be brought back.",
                    "Reset",
                    "Cancel"))
            {
                _cheats.ResetProgressAndQuit();
            }
        }

        private void Show(string state, bool enabled)
        {
            rootVisualElement.Q<HelpBox>("state").text = state;
            rootVisualElement.Q("cheats").SetEnabled(enabled);
        }

        private void OnClick(string button, Action action) => rootVisualElement.Q<Button>(button).clicked += action;

        private int ValueOf(string field) => rootVisualElement.Q<IntegerField>(field).value;
    }
}
