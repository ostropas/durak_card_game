using LitMotion;
using LitMotion.Extensions;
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
        private const float KnobSeconds = 0.15f;

        [SerializeField] private Toggle _toggle;
        [SerializeField] private GameObject _onBackground;
        [SerializeField] private RectTransform _knob;
        [SerializeField] private float _knobOffX;
        [SerializeField] private float _knobOnX;

        private MotionHandle _knobMotion;

        public Observable<bool> Changed => _toggle.onValueChanged.AsObservable(destroyCancellationToken);

        public void SetOn(bool on, bool animate)
        {
            _toggle.SetIsOnWithoutNotify(on);
            _onBackground.SetActive(on);
            _knobMotion.TryCancel();

            var knobX = on ? _knobOnX : _knobOffX;
            if (!animate || !isActiveAndEnabled)
            {
                var position = _knob.anchoredPosition;
                position.x = knobX;
                _knob.anchoredPosition = position;
                return;
            }

            _knobMotion = LMotion.Create(_knob.anchoredPosition.x, knobX, KnobSeconds)
                .WithEase(Ease.OutCubic)
                .BindToAnchoredPositionX(_knob);
        }

        private void OnDestroy() => _knobMotion.TryCancel();
    }
}
