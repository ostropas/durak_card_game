using Durak.Client.UI.Widgets;
using UnityEngine;

namespace Durak.Client.UI.Settings
{
    [DisallowMultipleComponent]
    public sealed class SettingsView : MonoBehaviour, ISettingsView
    {
        [SerializeField] private UiSlider _music;
        [SerializeField] private UiSlider _effects;
        [SerializeField] private UiSwitch _vibration;
        [SerializeField] private UiSwitch _performanceMode;

        public ISliderView Music => _music;
        public ISliderView Effects => _effects;
        public ISwitchView Vibration => _vibration;
        public ISwitchView PerformanceMode => _performanceMode;
    }
}
