using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Lifecycle;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Settings;
using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeSettings : ISettingsModel, ISettingsService
    {
        public readonly ReactiveProperty<float> Music = new(0.3f);
        public readonly ReactiveProperty<float> Effects = new(0.7f);
        public readonly ReactiveProperty<bool> VibrationOn = new(true);
        public readonly ReactiveProperty<bool> Performance = new(false);

        public ReadOnlyReactiveProperty<float> MusicVolume => Music;
        public ReadOnlyReactiveProperty<float> EffectsVolume => Effects;
        public ReadOnlyReactiveProperty<bool> Vibration => VibrationOn;
        public ReadOnlyReactiveProperty<bool> PerformanceMode => Performance;

        public void SetMusicVolume(float volume) => Music.Value = volume;
        public void SetEffectsVolume(float volume) => Effects.Value = volume;
        public void SetVibration(bool on) => VibrationOn.Value = on;
        public void SetPerformanceMode(bool on) => Performance.Value = on;
    }

    internal sealed class FakeSettingsStore : ISettingsStore
    {
        public readonly List<GameSettings> Saved = new();

        public FakeSettingsStore(GameSettings stored) => Stored = stored;

        public GameSettings Stored { get; private set; }

        public GameSettings Load() => Stored;

        public void Save(GameSettings settings)
        {
            Stored = settings;
            Saved.Add(settings);
        }
    }

    internal sealed class FakeSliderView : ISliderView
    {
        public readonly Subject<float> Drags = new();
        public float Value = -1f;

        public Observable<float> ValueChanged => Drags;

        public void SetValue(float value) => Value = value;
    }

    internal sealed class FakeSwitchView : ISwitchView
    {
        public readonly Subject<bool> Taps = new();
        public readonly List<(bool On, bool Animate)> Shown = new();

        public Observable<bool> Changed => Taps;

        public void SetOn(bool on, bool animate) => Shown.Add((on, animate));
    }

    internal sealed class FakeSettingsView : ISettingsView
    {
        public readonly FakeSliderView MusicView = new();
        public readonly FakeSliderView EffectsView = new();
        public readonly FakeSwitchView VibrationView = new();
        public readonly FakeSwitchView PerformanceView = new();
        public readonly Subject<Unit> LanguageTaps = new();
        public string Language;

        public ISliderView Music => MusicView;
        public ISliderView Effects => EffectsView;
        public ISwitchView Vibration => VibrationView;
        public ISwitchView PerformanceMode => PerformanceView;
        public Observable<Unit> LanguageClicked => LanguageTaps;

        public void ShowLanguage(string language) => Language = language;
    }

    internal sealed class FakeBackButton : IBackButton
    {
        public readonly Subject<Unit> Presses = new();

        public Observable<Unit> Pressed => Presses;
    }

    internal sealed class FakeAssetProvider : IAssetProvider
    {
        private readonly Dictionary<string, Object> _assets = new();
        private readonly Dictionary<string, UniTaskCompletionSource> _deferred = new();

        public readonly List<string> Loads = new();

        public FakeAssetProvider Add(string address, Object asset)
        {
            _assets.Add(address, asset);
            return this;
        }

        public UniTaskCompletionSource Defer(string address)
        {
            var load = new UniTaskCompletionSource();
            _deferred.Add(address, load);
            return load;
        }

        public UniTask<T> LoadAsync<T>(string address, CancellationToken cancellation) where T : Object
        {
            Loads.Add(address);
            var asset = (T)_assets[address];
            return _deferred.Remove(address, out var load) ? WaitThenReturn(load, asset) : UniTask.FromResult(asset);
        }

        private static async UniTask<T> WaitThenReturn<T>(UniTaskCompletionSource load, T asset)
        {
            await load.Task;
            return asset;
        }
    }

    internal sealed class FakeAppLifecycle : IAppLifecycle
    {
        public readonly Subject<Unit> Background = new();
        public readonly ReactiveProperty<bool> Paused = new();

        public Observable<Unit> Backgrounded => Background;
        public ReadOnlyReactiveProperty<bool> IsPaused => Paused;
    }

    internal sealed class FakeVibrator : IVibrator
    {
        public readonly List<(int Milliseconds, int Amplitude)> Pulses = new();

        public void Vibrate(int milliseconds, int amplitude) => Pulses.Add((milliseconds, amplitude));
    }

    internal sealed class FakeHaptics : IHapticsService
    {
        public int Taps;

        public void Tap() => Taps++;
    }

    internal sealed class FakeAudio : IAudioService
    {
        public readonly List<SoundId> Played = new();

        public void Play(SoundId sound) => Played.Add(sound);
    }
}
