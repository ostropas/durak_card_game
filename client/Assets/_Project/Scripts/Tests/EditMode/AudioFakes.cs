using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Audio;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeAudioClock : IAudioClock
    {
        public double Now { get; set; }
    }

    internal sealed class FakeMusicPlayer : IMusicPlayer
    {
        public readonly List<MusicPlaylist> Played = new();
        public readonly List<float> Ducks = new();

        public void Play(MusicPlaylist playlist) => Played.Add(playlist);
        public void DuckFor(float seconds) => Ducks.Add(seconds);
    }

    internal sealed class FakeClipLoader : IAudioClipLoader
    {
        private readonly Dictionary<string, AudioClip> _clips = new();
        private readonly List<(UniTaskCompletionSource<LoadedClip> Source, string Key)> _deferred = new();

        public readonly List<string> Loads = new();
        public readonly List<string> Released = new();
        public bool Defer;

        public AssetReferenceT<AudioClip> Add(string key, float seconds)
        {
            const int frequency = 1000;
            var clip = AudioClip.Create(key, Mathf.RoundToInt(seconds * frequency), 1, frequency, false);
            _clips.Add(key, clip);
            return new AssetReferenceT<AudioClip>(key);
        }

        public AudioClip ClipAt(string key) => _clips[key];

        public UniTask<LoadedClip> LoadAsync(string key, CancellationToken cancellation)
        {
            if (!_clips.ContainsKey(key))
            {
                return UniTask.FromException<LoadedClip>(new InvalidOperationException($"No clip at {key}."));
            }

            Loads.Add(key);
            if (!Defer)
            {
                return UniTask.FromResult(Clip(key));
            }

            var source = new UniTaskCompletionSource<LoadedClip>();
            _deferred.Add((source, key));
            return source.Task;
        }

        public void CompleteDeferred()
        {
            foreach (var (source, key) in _deferred)
            {
                source.TrySetResult(Clip(key));
            }

            _deferred.Clear();
        }

        public void FailDeferred()
        {
            foreach (var (source, key) in _deferred)
            {
                source.TrySetException(new InvalidOperationException($"{key} failed."));
            }

            _deferred.Clear();
        }

        public void DestroyClips()
        {
            foreach (var clip in _clips.Values)
            {
                Object.DestroyImmediate(clip);
            }
        }

        private LoadedClip Clip(string key) =>
            new(_clips[key], Disposable.Create((Released, key), static state => state.Released.Add(state.key)));
    }

    internal sealed class FakeRandom : IRandom
    {
        public int Value;
        public readonly List<int> Ranges = new();

        public int Next(int maxExclusive)
        {
            Ranges.Add(maxExclusive);
            return Value;
        }
    }
}
