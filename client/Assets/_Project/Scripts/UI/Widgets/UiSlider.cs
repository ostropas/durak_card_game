using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Widgets
{
    // ValueChanged reports only the player's drags; SetValue updates the slider and its label silently.
    [DisallowMultipleComponent]
    public sealed class UiSlider : MonoBehaviour, ISliderView
    {
        [SerializeField] private Slider _slider;
        [SerializeField] private TMP_Text _value;

        public Observable<float> ValueChanged => _slider.onValueChanged.AsObservable(destroyCancellationToken);

        public void SetValue(float value)
        {
            _slider.SetValueWithoutNotify(value);
            _value.SetText("{0}%", Mathf.RoundToInt(_slider.normalizedValue * 100f));
        }
    }
}
