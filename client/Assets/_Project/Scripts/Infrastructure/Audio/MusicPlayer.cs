using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Settings;
using LitMotion;
using R3;
using UnityEngine;
using VContainer.Unity;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class MusicPlayer : IMusicPlayer, IInitializable, IDisposable
    {
        public const float InterruptFadeSeconds = 0.15f;
        public const float ClockPollSeconds = 0.1f;
        public const float DuckedLevel = 0.25f;
        public const float DuckSeconds = 0.1f;
        public const float DuckReleaseSeconds = 0.6f;

        private readonly ISettingsModel _settings;
        private readonly IAudioClipLoader _loader;
        private readonly IMotionScheduler _motion;
        private readonly IAudioClock _clock;
        private readonly IScopeLifetime _lifetime;
        private readonly ILogger _logger;
        private readonly MusicChannel _first;
        private readonly MusicChannel _second;
        private PlaylistContent _current;
        private CancellationTokenSource _playing;
        private MotionHandle _duck;
        private float _duckLevel = 1f;
        private float _duckedUntil;

        public MusicPlayer(
            ISettingsModel settings,
            IAudioClipLoader loader,
            IMotionScheduler motion,
            IAudioClock clock,
            IScopeLifetime lifetime,
            ILogger logger,
            Transform parent)
        {
            _settings = settings;
            _loader = loader;
            _motion = motion;
            _clock = clock;
            _lifetime = lifetime;
            _logger = logger;
            var host = new GameObject("Music");
            host.transform.SetParent(parent, false);
            _first = new MusicChannel(host.AddComponent<AudioSource>());
            _second = new MusicChannel(host.AddComponent<AudioSource>());
        }

        public void Initialize() =>
            _settings.MusicVolume
                .Subscribe(this, static (_, player) => player.ApplyVolume())
                .AddTo(_lifetime);

        public void Play(MusicPlaylist playlist)
        {
            var content = PlaylistContent.From(playlist);
            if (content.Equals(_current))
            {
                return;
            }

            _current = content;
            StopPlaying();
            _playing = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            LogFailure(PlayAsync(content, _playing.Token)).Forget();
        }

        public void DuckFor(float seconds)
        {
            _duck.TryCancel();
            _duckedUntil = seconds;
            var total = seconds + DuckReleaseSeconds;
            _duck = LMotion.Create(0f, total, total)
                .WithScheduler(_motion)
                .Bind(this, static (elapsed, player) => player.SetDuckLevel(elapsed));
        }

        public void Dispose()
        {
            _duck.TryCancel();
            StopPlaying();
            _first.Stop();
            _second.Stop();
        }

        private async UniTask PlayAsync(PlaylistContent playlist, CancellationToken cancellation)
        {
            var tracks = playlist.TrackKeys;
            var crossfade = playlist.CrossfadeSeconds;
            if (tracks.Count == 0)
            {
                await FadeOutAsync(crossfade, cancellation);
                return;
            }

            var failures = 0;
            for (var index = 0; ; index = (index + 1) % tracks.Count)
            {
                var track = await TryLoadAsync(tracks[index], cancellation);
                if (track == null)
                {
                    if (++failures < tracks.Count)
                    {
                        continue;
                    }

                    _current = null;
                    await HoldAsync(crossfade, cancellation);
                    return;
                }

                failures = 0;
                MusicChannel channel;
                try
                {
                    channel = await FreeChannelAsync(cancellation);
                }
                catch
                {
                    track.Dispose();
                    throw;
                }

                channel.Start(track, loop: tracks.Count == 1, _clock.Now);
                await CrossfadeAsync(channel, crossfade, cancellation);
                if (tracks.Count == 1)
                {
                    return;
                }

                await WaitForClockAsync(channel.StartedAt, channel.EndsAt - crossfade, cancellation);
            }
        }

        private async UniTask<LoadedClip> TryLoadAsync(string key, CancellationToken cancellation)
        {
            LoadedClip track;
            try
            {
                track = await _loader.LoadAsync(key, cancellation);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                cancellation.ThrowIfCancellationRequested();
                _logger.LogException(exception);
                return null;
            }

            if (cancellation.IsCancellationRequested)
            {
                track.Dispose();
                cancellation.ThrowIfCancellationRequested();
            }

            return track;
        }

        private async UniTask<MusicChannel> FreeChannelAsync(CancellationToken cancellation)
        {
            var quieter = Quieter();
            await quieter.FadeAsync(0f, InterruptFadeSeconds, _motion, cancellation);
            return quieter;
        }

        private async UniTask HoldAsync(float crossfade, CancellationToken cancellation)
        {
            var louder = Quieter() == _first ? _second : _first;
            if (louder.Fade <= 0f)
            {
                return;
            }

            louder.KeepLooping();
            await CrossfadeAsync(louder, crossfade, cancellation);
        }

        private async UniTask CrossfadeAsync(MusicChannel target, float seconds, CancellationToken cancellation)
        {
            var other = target == _first ? _second : _first;
            await UniTask.WhenAll(target.FadeAsync(1f, seconds, _motion, cancellation), other.FadeAsync(0f, seconds, _motion, cancellation));
            other.Stop();
        }

        private async UniTask FadeOutAsync(float seconds, CancellationToken cancellation)
        {
            await UniTask.WhenAll(_first.FadeAsync(0f, seconds, _motion, cancellation), _second.FadeAsync(0f, seconds, _motion, cancellation));
            _first.Stop();
            _second.Stop();
        }

        private async UniTask WaitForClockAsync(double since, double until, CancellationToken cancellation)
        {
            var previous = since;
            for (var now = _clock.Now; now < until; now = _clock.Now)
            {
                // The DSP clock can restart when the audio output device changes, so a clock that went back is overdue.
                if (now < previous)
                {
                    return;
                }

                previous = now;
                await LMotion.Create(0f, 1f, (float)Math.Min(until - now, ClockPollSeconds))
                    .WithScheduler(_motion)
                    .RunWithoutBinding()
                    .ToUniTask(cancellation);
            }
        }

        private MusicChannel Quieter() => _first.Fade <= _second.Fade ? _first : _second;

        private void SetDuckLevel(float elapsed)
        {
            _duckLevel = elapsed < _duckedUntil
                ? Mathf.Lerp(1f, DuckedLevel, elapsed / DuckSeconds)
                : Mathf.Lerp(DuckedLevel, 1f, (elapsed - _duckedUntil) / DuckReleaseSeconds);
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            var volume = _settings.MusicVolume.CurrentValue * _duckLevel;
            _first.SetVolume(volume);
            _second.SetVolume(volume);
        }

        private void StopPlaying()
        {
            if (_playing == null)
            {
                return;
            }

            _playing.Cancel();
            _playing.Dispose();
            _playing = null;
        }

        private async UniTaskVoid LogFailure(UniTask playing)
        {
            try
            {
                await playing;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private sealed class MusicChannel
        {
            private readonly AudioSource _source;
            private LoadedClip _track;
            private MotionHandle _fade;
            private float _volume;

            public MusicChannel(AudioSource source)
            {
                _source = source;
                _source.playOnAwake = false;
                _source.volume = 0f;
            }

            public float Fade { get; private set; }
            public double StartedAt { get; private set; }
            public double EndsAt { get; private set; }

            public void Start(LoadedClip track, bool loop, double now)
            {
                Stop();
                _track = track;
                StartedAt = now;
                EndsAt = now + track.Clip.length;
                _source.clip = track.Clip;
                _source.loop = loop;
                _source.Play();
            }

            public void KeepLooping()
            {
                if (_source)
                {
                    _source.loop = true;
                }
            }

            public UniTask FadeAsync(float to, float seconds, IMotionScheduler scheduler, CancellationToken cancellation)
            {
                _fade.TryCancel();
                if (seconds <= 0f || Mathf.Approximately(Fade, to))
                {
                    SetFade(to);
                    return UniTask.CompletedTask;
                }

                _fade = LMotion.Create(Fade, to, seconds)
                    .WithScheduler(scheduler)
                    .Bind(this, static (fade, channel) => channel.SetFade(fade));
                return _fade.ToUniTask(cancellation);
            }

            public void SetVolume(float volume)
            {
                _volume = volume;
                SetFade(Fade);
            }

            public void Stop()
            {
                _fade.TryCancel();
                if (_source)
                {
                    _source.Stop();
                    _source.clip = null;
                }

                SetFade(0f);
                _track?.Dispose();
                _track = null;
            }

            private void SetFade(float fade)
            {
                Fade = fade;
                if (_source)
                {
                    _source.volume = fade * _volume;
                }
            }
        }
    }
}
