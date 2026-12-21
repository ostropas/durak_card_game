using UnityEngine;

namespace Durak.Client.MainMenu.Content
{
    [DisallowMultipleComponent]
    public sealed class ContentView : MonoBehaviour, IContentView
    {
        [SerializeField] private GameObject _home;
        [SerializeField] private GameObject _placeholder;

        public void ShowHome() => Show(home: true);

        public void ShowPlaceholder() => Show(home: false);

        private void Show(bool home)
        {
            _home.SetActive(home);
            _placeholder.SetActive(!home);
        }
    }
}
