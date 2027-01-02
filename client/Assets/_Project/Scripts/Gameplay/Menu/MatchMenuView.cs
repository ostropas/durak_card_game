using Durak.Client.UI.Settings;
using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Menu
{
    [DisallowMultipleComponent]
    public sealed class MatchMenuView : MonoBehaviour
    {
        [SerializeField] private SettingsView _settings;
        [SerializeField] private UiButton _mainMenu;

        public SettingsView Settings => _settings;
        public Observable<Unit> MainMenuClicked => _mainMenu.Clicked;

        public void SetMainMenuShown(bool shown) => _mainMenu.gameObject.SetActive(shown);
    }
}
