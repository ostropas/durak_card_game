using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.UI.Settings
{
    public sealed class SettingsPresenter : IWindowPresenter
    {
        private readonly ISettingsView _view;
        private readonly ISettingsModel _model;
        private readonly ISettingsService _settings;

        public SettingsPresenter(ISettingsView view, ISettingsModel model, ISettingsService settings)
        {
            _view = view;
            _model = model;
            _settings = settings;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _model.MusicVolume
                .Subscribe(_view.Music, static (volume, slider) => slider.SetValue(volume))
                .AddTo(untilClosed);
            _model.EffectsVolume
                .Subscribe(_view.Effects, static (volume, slider) => slider.SetValue(volume))
                .AddTo(untilClosed);
            _model.Vibration
                .Subscribe((Switch: _view.Vibration, Model: _model), static (on, state) => Show(state.Switch, on, state.Model))
                .AddTo(untilClosed);
            _model.PerformanceMode
                .Subscribe((Switch: _view.PerformanceMode, Model: _model), static (on, state) => Show(state.Switch, on, state.Model))
                .AddTo(untilClosed);

            _view.Music.ValueChanged
                .Subscribe(_settings, static (volume, settings) => settings.SetMusicVolume(volume))
                .AddTo(untilClosed);
            _view.Effects.ValueChanged
                .Subscribe(_settings, static (volume, settings) => settings.SetEffectsVolume(volume))
                .AddTo(untilClosed);
            _view.Vibration.Changed
                .Subscribe(_settings, static (on, settings) => settings.SetVibration(on))
                .AddTo(untilClosed);
            _view.PerformanceMode.Changed
                .Subscribe(_settings, static (on, settings) => settings.SetPerformanceMode(on))
                .AddTo(untilClosed);
        }

        private static void Show(ISwitchView view, bool on, ISettingsModel model) =>
            view.SetOn(on, animate: !model.PerformanceMode.CurrentValue);
    }
}
