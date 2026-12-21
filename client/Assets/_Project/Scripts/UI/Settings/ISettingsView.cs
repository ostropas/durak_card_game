using Durak.Client.UI.Widgets;

namespace Durak.Client.UI.Settings
{
    public interface ISettingsView
    {
        ISliderView Music { get; }
        ISliderView Effects { get; }
        ISwitchView Vibration { get; }
        ISwitchView PerformanceMode { get; }
    }
}
