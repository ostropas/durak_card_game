using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Audio;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchSounds : IAsyncStartable, IDisposable
    {
        private readonly MatchPlayback _playback;
        private readonly ISoundBank _bank;
        private readonly IAudioService _audio;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;
        private IDisposable _loaded;

        public MatchSounds(MatchPlayback playback, ISoundBank bank, IAudioService audio, ILogger logger, IScopeLifetime lifetime)
        {
            _playback = playback;
            _bank = bank;
            _audio = audio;
            _logger = logger;
            _lifetime = lifetime;
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            try
            {
                _loaded = await _bank.LoadAsync(SoundGroup.Gameplay, cancellation);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
                return;
            }

            _playback.Shown
                .Pairwise()
                .Where(static frames => frames.Current != null)
                .Subscribe(this, static (frames, sounds) => sounds.PlayFor(frames.Previous, frames.Current))
                .AddTo(_lifetime);
        }

        public void Dispose() => _loaded?.Dispose();

        private void PlayFor(MatchFrame previous, MatchFrame shown)
        {
            _audio.Play(OfCards(previous, shown));

            if (IsPlayersTurn(shown) && !IsPlayersTurn(previous))
            {
                _audio.Play(SoundId.YourTurn);
            }

            if (shown.State.IsFinished && previous is not { State: { IsFinished: true } })
            {
                _audio.Play(OfResult(shown.State.View));
            }
        }

        private static SoundId OfCards(MatchFrame previous, MatchFrame shown) => shown.Motion switch
        {
            MatchMotion.Beaten => SoundId.CardsBeaten,
            MatchMotion.Taken => SoundId.CardsTaken,
            MatchMotion.Move when previous == null => SoundId.CardsDealt,
            MatchMotion.Move when CardsOnTable(shown) > CardsOnTable(previous) => SoundId.CardPlayed,
            MatchMotion.Move when shown.State.View.DeckCount < previous.State.View.DeckCount => SoundId.CardsDrawn,
            _ => SoundId.None
        };

        private static SoundId OfResult(MatchView view)
        {
            if (view.Loser is not { } loser)
            {
                return SoundId.None;
            }

            return loser == view.Seat ? SoundId.MatchLost : SoundId.MatchWon;
        }

        private static bool IsPlayersTurn(MatchFrame frame) => frame is { State: { Clock: { } clock, View: { } view } } && clock.Seat == view.Seat;

        private static int CardsOnTable(MatchFrame frame) => frame.State.View.Table.Sum(static slot => slot.Defense == null ? 1 : 2);
    }
}
