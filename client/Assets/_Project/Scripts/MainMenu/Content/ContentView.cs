using UnityEngine;

namespace Durak.Client.MainMenu.Content
{
    [DisallowMultipleComponent]
    public sealed class ContentView : MonoBehaviour, IContentView
    {
        [SerializeField] private GameObject _events;
        [SerializeField] private GameObject _home;
        [SerializeField] private GameObject _shop;

        public void ShowEvents() => Show(_events);

        public void ShowHome() => Show(_home);

        public void ShowShop() => Show(_shop);

        private void Show(GameObject content)
        {
            _events.SetActive(content == _events);
            _home.SetActive(content == _home);
            _shop.SetActive(content == _shop);
        }
    }
}
