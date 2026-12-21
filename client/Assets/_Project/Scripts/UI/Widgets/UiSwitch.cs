using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Widgets
{
    // Changed reports only the player's taps. The Toggle has no graphic of its own,
    // so nothing on screen moves until SetOn shows the model's value.
    [DisallowMultipleComponent]
    public sealed class UiSwitch : MonoBehaviour, ISwitchView
    {
        [SerializeField] private Toggle _toggle;
        [SerializeField] private GameObject _onBackground;
        [SerializeField] private RectTransform _knob;
        [SerializeField] private float _knobOffX;
        [SerializeField] private float _knobOnX;

        public Observable<bool> Changed => _toggle.onValueChanged.AsObservable(destroyCancellationToken);

        public void SetOn(bool on)
        {
            _toggle.SetIsOnWithoutNotify(on);
            _onBackground.SetActive(on);
            var position = _knob.anchoredPosition;
            position.x = on ? _knobOnX : _knobOffX;
            _knob.anchoredPosition = position;
        }
    }
}
