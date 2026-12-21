using System;
using System.Collections.Generic;
using Durak.Client.Infrastructure.Lifecycle;
using R3;
using UnityEngine;

namespace Durak.Client.Infrastructure.Settings
{
    public sealed class SettingsService : ISettingsModel, ISettingsService, IDisposable
    {
        public const int SettleFrames = 30;

        private readonly ISettingsStore _store;
        private readonly ReactiveProperty<float> _musicVolume;
        private readonly ReactiveProperty<float> _effectsVolume;
        private readonly ReactiveProperty<bool> _vibration;
        private readonly ReactiveProperty<bool> _performanceMode;
        private readonly Subject<Unit> _changed = new();
        private readonly IDisposable _saving;
        private bool _unsaved;

        public SettingsService(ISettingsStore store, IAppLifecycle lifecycle, FrameProvider frames)
        {
            _store = store;
            var saved = store.Load();
            _musicVolume = new ReactiveProperty<float>(Mathf.Clamp01(saved.MusicVolume));
            _effectsVolume = new ReactiveProperty<float>(Mathf.Clamp01(saved.EffectsVolume));
            _vibration = new ReactiveProperty<bool>(saved.Vibration);
            _performanceMode = new ReactiveProperty<bool>(saved.PerformanceMode);
            _saving = _changed
                .DebounceFrame(SettleFrames, frames)
                .Merge(lifecycle.Backgrounded)
                .Subscribe(this, static (_, settings) => settings.SaveChanges());
        }

        public ReadOnlyReactiveProperty<float> MusicVolume => _musicVolume;
        public ReadOnlyReactiveProperty<float> EffectsVolume => _effectsVolume;
        public ReadOnlyReactiveProperty<bool> Vibration => _vibration;
        public ReadOnlyReactiveProperty<bool> PerformanceMode => _performanceMode;

        public void SetMusicVolume(float volume) => Change(_musicVolume, Mathf.Clamp01(volume));

        public void SetEffectsVolume(float volume) => Change(_effectsVolume, Mathf.Clamp01(volume));

        public void SetVibration(bool on) => Change(_vibration, on);

        public void SetPerformanceMode(bool on) => Change(_performanceMode, on);

        public void Dispose()
        {
            _saving.Dispose();
            SaveChanges();

            _changed.Dispose();
            _musicVolume.Dispose();
            _effectsVolume.Dispose();
            _vibration.Dispose();
            _performanceMode.Dispose();
        }

        private void Change<T>(ReactiveProperty<T> property, T value)
        {
            if (EqualityComparer<T>.Default.Equals(property.Value, value))
            {
                return;
            }

            property.Value = value;
            _unsaved = true;
            _changed.OnNext(Unit.Default);
        }

        private void SaveChanges()
        {
            if (!_unsaved)
            {
                return;
            }

            _store.Save(new GameSettings(_musicVolume.Value, _effectsVolume.Value, _vibration.Value, _performanceMode.Value));
            _unsaved = false;
        }
    }
}
