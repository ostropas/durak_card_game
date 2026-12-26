using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Settings;
using R3;
using UnityEngine;
using VContainer.Unity;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class AudioService : IAudioService, ISoundBank, IInitializable, IDisposable
    {
        public const int VoiceCount = 8;

        private readonly Dictionary<SoundId, LoadedSound> _loaded = new();
        private readonly HashSet<SoundId> _loading = new();
        private readonly IReadOnlyList<SoundEntry> _sounds;
        private readonly IAudioClipLoader _loader;
        private readonly IAudioClock _clock;
        private readonly IRandom _random;
        private readonly ISettingsModel _settings;
        private readonly IMusicPlayer _music;
        private readonly IScopeLifetime _lifetime;
        private readonly ILogger _logger;
        private readonly Voice[] _voices = new Voice[VoiceCount];
        private int _nextVoice;

        public AudioService(
            SoundCatalog catalog,
            IAudioClipLoader loader,
            IAudioClock clock,
            IRandom random,
            ISettingsModel settings,
            IMusicPlayer music,
            IScopeLifetime lifetime,
            ILogger logger,
            Transform parent)
        {
            _sounds = catalog.Sounds;
            _loader = loader;
            _clock = clock;
            _random = random;
            _settings = settings;
            _music = music;
            _lifetime = lifetime;
            _logger = logger;

            var ids = new HashSet<SoundId>();
            foreach (var entry in _sounds)
            {
                if (!ids.Add(entry.Id))
                {
                    throw new InvalidOperationException($"{entry.Id} appears twice in the sound catalog.");
                }
            }

            var host = new GameObject("Effects");
            host.transform.SetParent(parent, false);
            for (var i = 0; i < _voices.Length; i++)
            {
                _voices[i] = new Voice(host.AddComponent<AudioSource>());
            }
        }

        public void Initialize() =>
            _settings.EffectsVolume
                .Subscribe(_voices, static (volume, voices) =>
                {
                    foreach (var voice in voices)
                    {
                        voice.SetVolume(volume);
                    }
                })
                .AddTo(_lifetime);

        public async UniTask<IDisposable> LoadAsync(SoundGroup group, CancellationToken cancellation)
        {
            var loaded = new List<LoadedSound>();
            foreach (var entry in _sounds)
            {
                if (entry.Group != group)
                {
                    continue;
                }

                if (_loaded.ContainsKey(entry.Id) || _loading.Contains(entry.Id))
                {
                    throw new InvalidOperationException($"{entry.Id} is already loaded.");
                }

                loaded.Add(new LoadedSound(entry));
            }

            foreach (var sound in loaded)
            {
                _loading.Add(sound.Entry.Id);
            }

            try
            {
                foreach (var sound in loaded)
                {
                    foreach (var variant in sound.Entry.Variants)
                    {
                        sound.Clips.Add(await _loader.LoadAsync(variant.Clip.RuntimeKey.ToString(), cancellation));
                        cancellation.ThrowIfCancellationRequested();
                    }
                }
            }
            catch
            {
                Release(loaded);
                throw;
            }
            finally
            {
                foreach (var sound in loaded)
                {
                    _loading.Remove(sound.Entry.Id);
                }
            }

            foreach (var sound in loaded)
            {
                _loaded.Add(sound.Entry.Id, sound);
            }

            return Disposable.Create((Service: this, Sounds: loaded), static state => state.Service.Unload(state.Sounds));
        }

        public void Play(SoundId sound)
        {
            if (sound == SoundId.None)
            {
                return;
            }

            if (!_loaded.TryGetValue(sound, out var loaded))
            {
                _logger.LogWarning(nameof(AudioService), $"{sound} is not loaded.");
                return;
            }

            var now = _clock.Now;
            var tooSoon = now >= loaded.LastPlayed && now - loaded.LastPlayed < loaded.Entry.MinIntervalSeconds;
            if (tooSoon || loaded.Clips.Count == 0)
            {
                return;
            }

            loaded.LastPlayed = now;
            var index = _random.Next(loaded.Clips.Count);
            var variant = loaded.Entry.Variants[index];
            var clip = loaded.Clips[index].Clip;
            _voices[_nextVoice].Play(clip, variant.Volume, variant.Pitch);
            _nextVoice = (_nextVoice + 1) % _voices.Length;

            if (loaded.Entry.DucksMusic && _settings.EffectsVolume.CurrentValue > 0f)
            {
                _music.DuckFor(clip.length / variant.Pitch);
            }
        }

        public void Dispose()
        {
            foreach (var voice in _voices)
            {
                voice.Stop();
            }

            foreach (var sound in _loaded.Values)
            {
                sound.Release();
            }

            _loaded.Clear();
        }

        private void Unload(List<LoadedSound> sounds)
        {
            foreach (var sound in sounds)
            {
                if (_loaded.TryGetValue(sound.Entry.Id, out var current) && current == sound)
                {
                    _loaded.Remove(sound.Entry.Id);
                }

                foreach (var clip in sound.Clips)
                {
                    foreach (var voice in _voices)
                    {
                        voice.StopIfPlaying(clip.Clip);
                    }
                }
            }

            Release(sounds);
        }

        private static void Release(List<LoadedSound> sounds)
        {
            foreach (var sound in sounds)
            {
                sound.Release();
            }
        }

        private sealed class LoadedSound
        {
            public LoadedSound(SoundEntry entry) => Entry = entry;

            public SoundEntry Entry { get; }
            public List<LoadedClip> Clips { get; } = new();
            public double LastPlayed { get; set; } = double.NegativeInfinity;

            public void Release()
            {
                foreach (var clip in Clips)
                {
                    clip.Dispose();
                }

                Clips.Clear();
            }
        }

        private sealed class Voice
        {
            private readonly AudioSource _source;
            private float _clipVolume = 1f;
            private float _volume;

            public Voice(AudioSource source)
            {
                _source = source;
                _source.playOnAwake = false;
            }

            public void Play(AudioClip clip, float clipVolume, float pitch)
            {
                _clipVolume = clipVolume;
                _source.clip = clip;
                _source.pitch = pitch;
                _source.volume = _clipVolume * _volume;
                _source.Play();
            }

            public void SetVolume(float volume)
            {
                _volume = volume;
                if (_source)
                {
                    _source.volume = _clipVolume * _volume;
                }
            }

            public void StopIfPlaying(AudioClip clip)
            {
                if (_source && _source.clip == clip)
                {
                    Stop();
                }
            }

            public void Stop()
            {
                if (_source)
                {
                    _source.Stop();
                    _source.clip = null;
                }
            }
        }
    }
}
