using Durak.Client.UI.Widgets;
using R3;

namespace Durak.Client.UI.Settings
{
    public interface ISettingsView
    {
        ISliderView Music { get; }
        ISliderView Effects { get; }
        ISwitchView Vibration { get; }
        ISwitchView PerformanceMode { get; }
        Observable<Unit> LanguageClicked { get; }
        void ShowLanguage(string language);
    }
}
