using Durak.Client.UI.Widgets;
using R3;
using TMPro;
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
        [SerializeField] private UiButton _language;
        [SerializeField] private TMP_Text _languageName;

        public ISliderView Music => _music;
        public ISliderView Effects => _effects;
        public ISwitchView Vibration => _vibration;
        public ISwitchView PerformanceMode => _performanceMode;
        public Observable<Unit> LanguageClicked => _language.Clicked;

        public void ShowLanguage(string language) => _languageName.text = language;
    }
}
