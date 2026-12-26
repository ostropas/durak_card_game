using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Audio;
using LitMotion;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer;
using Logger = UnityEngine.Logger;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MusicPlayerTests
    {
        private const float Crossfade = 1f;
        private const float Volume = 0.3f;

        private FakeSettings _settings;
        private FakeClipLoader _loader;
        private FakeAudioClock _clock;
        private ManualMotionDispatcher _motion;
        private ScopeLifetime _lifetime;
        private RecordingLogHandler _log;
        private GameObject _parent;
        private MusicPlayer _player;
        private readonly List<MusicPlaylist> _playlists = new();

        [SetUp]
        public void SetUp()
        {
            _settings = new FakeSettings();
            _settings.Music.Value = Volume;
            _loader = new FakeClipLoader();
            _clock = new FakeAudioClock();
            _motion = new ManualMotionDispatcher();
            _lifetime = new ScopeLifetime();
            _log = new RecordingLogHandler();
            _parent = new GameObject("Root");
            _player = new MusicPlayer(_settings, _loader, _motion.Scheduler, _clock, _lifetime, new Logger(_log), _parent.transform);
            _player.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _player.Dispose();
            _lifetime.Dispose();
            if (_parent)
            {
                Object.DestroyImmediate(_parent);
            }

            foreach (var playlist in _playlists)
            {
                if (playlist)
                {
                    Object.DestroyImmediate(playlist);
                }
            }

            _playlists.Clear();

            _loader.DestroyClips();
        }

        [Test]
        public void SingleTrack_FadesInLoopedAndFollowsTheVolume()
        {
            var track = _loader.Add("menu", 10f);

            _player.Play(Playlist(track));

            var source = Playing("menu");
            Assert.That(source.loop, Is.True);
            Assert.That(source.volume, Is.EqualTo(0f));

            Advance(Crossfade / 2f);
            Assert.That(source.volume, Is.EqualTo(Volume / 2f).Within(0.02f));

            Advance(Crossfade);
            Assert.That(source.volume, Is.EqualTo(Volume).Within(0.001f));

            _settings.Music.Value = 0.8f;
            Assert.That(source.volume, Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void AnotherPlaylist_CrossfadesAndReleasesThePreviousTrack()
        {
            var menu = _loader.Add("menu", 10f);
            var match = _loader.Add("match", 10f);
            _player.Play(Playlist(menu));
            Advance(Crossfade * 2f);
            var menuSource = Playing("menu");

            _player.Play(Playlist(match));
            Advance(Crossfade / 2f);

            var matchSource = Playing("match");
            Assert.That(menuSource.volume, Is.EqualTo(Volume / 2f).Within(0.02f));
            Assert.That(matchSource.volume, Is.EqualTo(Volume / 2f).Within(0.02f));
            Assert.That(_loader.Released, Is.Empty);

            Advance(Crossfade);
            Assert.That(matchSource.volume, Is.EqualTo(Volume).Within(0.001f));
            Assert.That(menuSource.clip, Is.Null);
            Assert.That(_loader.Released, Is.EqualTo(new[] { "menu" }));
        }

        [Test]
        public void PlaylistWithTheSameTracks_KeepsTheTrackPlaying()
        {
            var track = _loader.Add("menu", 10f);
            var playlist = Playlist(track);
            _player.Play(playlist);
            Advance(Crossfade * 2f);
            Object.DestroyImmediate(playlist);

            _player.Play(Playlist(track));
            Advance(Crossfade * 2f);

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "menu" }));
            Assert.That(Playing("menu").volume, Is.EqualTo(Volume).Within(0.001f));
        }

        [Test]
        public void SeveralTracks_PlayInOrderAndWrapAround()
        {
            const float length = 4f;
            var first = _loader.Add("first", length);
            var second = _loader.Add("second", length);

            _player.Play(Playlist(first, second));
            Assert.That(Playing("first").loop, Is.False);

            Advance(length - Crossfade - 0.2f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first" }));

            Advance(0.4f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second" }));

            Assert.That(_loader.Released, Is.Empty);
            Advance(length - Crossfade + 0.3f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second", "first" }));
            Assert.That(_loader.Released, Is.EqualTo(new[] { "first" }));
        }

        [Test]
        public void NextTrack_WaitsForTheAudioClockNotForFrames()
        {
            _player.Play(Playlist(_loader.Add("first", 4f), _loader.Add("second", 4f)));
            Advance(Crossfade);

            AdvanceFrames(10f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first" }));

            _clock.Now += 2.5;
            AdvanceFrames(MusicPlayer.ClockPollSeconds * 2f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void ClockThatGoesBack_StartsTheNextTrack()
        {
            _player.Play(Playlist(_loader.Add("first", 4f), _loader.Add("second", 4f)));
            Advance(Crossfade + 0.2f);
            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first" }));

            _clock.Now = 0.01;
            AdvanceFrames(MusicPlayer.ClockPollSeconds * 2f);

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void ClockThatGoesBackDuringTheCrossfade_StartsTheNextTrack()
        {
            _clock.Now = 100d;
            _player.Play(Playlist(_loader.Add("first", 4f), _loader.Add("second", 4f)));
            Advance(Crossfade / 2f);

            _clock.Now = 0.01;
            Advance(Crossfade / 2f + MusicPlayer.ClockPollSeconds * 2f);

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void StopWhileTheQuieterTrackFadesOut_ReleasesTheTrackJustLoaded()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            _player.Play(Playlist(_loader.Add("match", 10f)));
            Advance(Crossfade * 0.3f);
            _player.Play(Playlist(_loader.Add("lobby", 10f)));

            _player.Dispose();

            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "menu", "match", "lobby" }));
        }

        [Test]
        public void LoadThatFailsAfterASwitch_LeavesTheNewPlaylistAlone()
        {
            var menu = _loader.Add("menu", 10f);
            _loader.Defer = true;
            _player.Play(Playlist(_loader.Add("late", 10f)));
            _loader.Defer = false;
            _player.Play(Playlist(menu));
            Advance(Crossfade / 2f);

            _loader.FailDeferred();
            Advance(Crossfade * 2f);
            _player.Play(Playlist(menu));

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "late", "menu" }));
            Assert.That(_log.Messages, Is.Empty);
            Assert.That(Playing("menu").volume, Is.EqualTo(Volume).Within(0.001f));
        }

        [Test]
        public void SwitchDuringACrossfade_FadesTheIncomingTrackOutInsteadOfCuttingIt()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            _player.Play(Playlist(_loader.Add("match", 10f)));
            Advance(Crossfade * 0.3f);
            var match = Playing("match");
            var interrupted = match.volume;

            _player.Play(Playlist(_loader.Add("lobby", 10f)));
            Assert.That(match.clip, Is.Not.Null);
            Assert.That(match.volume, Is.EqualTo(interrupted));

            Advance(MusicPlayer.InterruptFadeSeconds / 2f);
            Assert.That(match.volume, Is.GreaterThan(0f).And.LessThan(interrupted));

            Advance(MusicPlayer.InterruptFadeSeconds + Crossfade);
            Assert.That(Playing("lobby").volume, Is.EqualTo(Volume).Within(0.001f));
            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "menu", "match" }));
        }

        [Test]
        public void TrackThatFailsToLoad_IsSkipped()
        {
            const float length = 4f;
            _player.Play(Playlist(_loader.Add("first", length), new AssetReferenceT<AudioClip>("missing"), _loader.Add("second", length)));

            Advance(length);

            Assert.That(_loader.Loads, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(_log.Messages, Has.Some.Contains("missing"));
        }

        [Test]
        public void PlaylistThatFailsToLoad_KeepsThePlayingTrackLoopingAndCanBeRetried()
        {
            _player.Play(Playlist(_loader.Add("first", 10f), _loader.Add("second", 10f)));
            Advance(Crossfade * 2f);
            var first = Playing("first");
            Assert.That(first.loop, Is.False);
            var broken = Playlist(new AssetReferenceT<AudioClip>("missing"));

            _player.Play(broken);
            Advance(Crossfade * 2f);
            _player.Play(broken);

            Assert.That(first.loop, Is.True);
            Assert.That(first.volume, Is.EqualTo(Volume).Within(0.001f));
            Assert.That(_log.Messages.Count(message => message.Contains("missing")), Is.EqualTo(2));
        }

        [Test]
        public void PlaylistThatFailsDuringACrossfade_SettlesOnTheLouderTrack()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            _player.Play(Playlist(_loader.Add("match", 10f)));
            Advance(Crossfade * 0.7f);

            _player.Play(Playlist(new AssetReferenceT<AudioClip>("missing")));
            Advance(Crossfade * 2f);

            Assert.That(Playing("match").volume, Is.EqualTo(Volume).Within(0.001f));
            Assert.That(_loader.Released, Is.EqualTo(new[] { "menu" }));
        }

        [Test]
        public void EmptyPlaylist_FadesTheMusicOut()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            var source = Playing("menu");

            _player.Play(Playlist());
            Advance(Crossfade * 2f);

            Assert.That(source.clip, Is.Null);
            Assert.That(_loader.Released, Is.EqualTo(new[] { "menu" }));
        }

        [Test]
        public void Dispose_ReleasesTheTracksAndStopsLoading()
        {
            var pending = _loader.Add("pending", 10f);
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            _loader.Defer = true;
            _player.Play(Playlist(pending));

            _player.Dispose();
            _loader.CompleteDeferred();

            Assert.That(_loader.Released, Is.EquivalentTo(new[] { "menu", "pending" }));
            Assert.That(_parent.GetComponentsInChildren<AudioSource>().Where(source => source.clip != null), Is.Empty);
        }

        [Test]
        public void LoadThatFinishesAfterASwitch_IsReleased()
        {
            var late = _loader.Add("late", 10f);
            _loader.Defer = true;
            _player.Play(Playlist(late));
            _loader.Defer = false;
            _player.Play(Playlist(_loader.Add("menu", 10f)));

            _loader.CompleteDeferred();
            Advance(Crossfade * 2f);

            Assert.That(_loader.Released, Is.EqualTo(new[] { "late" }));
            Assert.That(Playing("menu").volume, Is.EqualTo(Volume).Within(0.001f));
        }

        [Test]
        public void DisposeAfterTheHostIsDestroyed_StillReleasesTheTracks()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            Object.DestroyImmediate(_parent);

            _player.Dispose();

            Assert.That(_loader.Released, Is.EqualTo(new[] { "menu" }));
        }

        [Test]
        public void Duck_QuietensTheMusicForTheGivenTimeThenBringsItBack()
        {
            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);
            var source = Playing("menu");

            _player.DuckFor(1f);
            Advance(0.5f);
            Assert.That(source.volume, Is.EqualTo(Volume * 0.25f).Within(0.001f));

            _settings.Music.Value = 0.8f;
            Assert.That(source.volume, Is.EqualTo(0.8f * 0.25f).Within(0.001f));

            Advance(0.45f);
            Assert.That(source.volume, Is.EqualTo(0.8f * 0.25f).Within(0.001f));

            Advance(1f);
            Assert.That(source.volume, Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void TrackThatStartsWhileDucked_IsQuietToo()
        {
            _player.DuckFor(5f);
            Advance(0.5f);

            _player.Play(Playlist(_loader.Add("menu", 10f)));
            Advance(Crossfade * 2f);

            Assert.That(Playing("menu").volume, Is.EqualTo(Volume * 0.25f).Within(0.001f));
        }

        [Test]
        public void SceneMusic_PlaysTheScenePlaylistWhenTheScopeIsBuilt()
        {
            var player = new FakeMusicPlayer();
            var playlist = Playlist(_loader.Add("menu", 10f));
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IMusicPlayer>(player);
            builder.RegisterSceneMusic(playlist);

            using var container = builder.Build();

            Assert.That(player.Played, Is.EqualTo(new[] { playlist }));
        }

        private AudioSource Playing(string name) =>
            _parent.GetComponentsInChildren<AudioSource>().Single(source => source.clip && source.clip.name == name);

        private MusicPlaylist Playlist(params AssetReferenceT<AudioClip>[] tracks)
        {
            var playlist = MusicPlaylist.Create(Crossfade, tracks);
            _playlists.Add(playlist);
            return playlist;
        }

        private void Advance(float seconds) => Step(seconds, advanceClock: true);

        private void AdvanceFrames(float seconds) => Step(seconds, advanceClock: false);

        private void Step(float seconds, bool advanceClock)
        {
            const float step = 0.05f;
            for (var elapsed = 0f; elapsed < seconds - 0.0001f; elapsed += step)
            {
                var delta = Mathf.Min(step, seconds - elapsed);
                if (advanceClock)
                {
                    _clock.Now += delta;
                }

                _motion.Update(delta);
            }
        }
    }
}
