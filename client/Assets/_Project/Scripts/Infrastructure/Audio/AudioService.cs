using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Settings;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class AudioService : IAudioService, IInitializable
    {
        private readonly ISettingsModel _settings;
        private readonly IScopeLifetime _lifetime;
        private readonly AudioSource _music;
        private readonly AudioSource _effects;

        public AudioService(ISettingsModel settings, IScopeLifetime lifetime, Transform parent)
        {
            _settings = settings;
            _lifetime = lifetime;

            var host = new GameObject("Audio");
            host.transform.SetParent(parent, false);
            _music = host.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _effects = host.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
        }

        public void Initialize()
        {
            _settings.MusicVolume
                .Subscribe(_music, static (volume, source) => source.volume = volume)
                .AddTo(_lifetime);

            _settings.EffectsVolume
                .Subscribe(_effects, static (volume, source) => source.volume = volume)
                .AddTo(_lifetime);
        }

        public void PlayEffect(AudioClip clip) => _effects.PlayOneShot(clip);

        public void PlayMusic(AudioClip clip)
        {
            if (_music.clip == clip && _music.isPlaying)
            {
                return;
            }

            _music.clip = clip;
            _music.Play();
        }
    }
}
