using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Widgets
{
    [RequireComponent(typeof(Button))]
    [DisallowMultipleComponent]
    public sealed class UiButton : MonoBehaviour
    {
        [SerializeField] private Button _button;

        public Observable<Unit> Clicked => _button.onClick.AsObservable(destroyCancellationToken);

        public void SetInteractable(bool interactable) => _button.interactable = interactable;

        private void Reset() => _button = GetComponent<Button>();
    }
}
