using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Header
{
    [DisallowMultipleComponent]
    public sealed class HeaderView : MonoBehaviour, IHeaderView
    {
        [SerializeField] private PlayerHeader _player;
        [SerializeField] private UiButton _chat;
        [SerializeField] private UiButton _settings;

        public IPlayerHeaderView Player => _player;
        public Observable<Unit> ChatClicked => _chat.Clicked;
        public Observable<Unit> SettingsClicked => _settings.Clicked;
    }
}
