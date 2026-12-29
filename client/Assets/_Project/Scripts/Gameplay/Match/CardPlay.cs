using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Match
{
    public sealed class CardPlay : IInitializable, IDisposable
    {
        private readonly ReactiveProperty<Card> _selected = new();
        private readonly IMatchModel _model;
        private readonly MatchPlayback _playback;
        private readonly IMatchService _match;
        private readonly IScopeLifetime _lifetime;
        private Card _inFingers;

        public CardPlay(IMatchModel model, MatchPlayback playback, IMatchService match, IScopeLifetime lifetime)
        {
            _model = model;
            _playback = playback;
            _match = match;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<Card> Selected => _selected;

        public void Initialize() =>
            _model.State
                .Subscribe(this, static (state, play) => play.StartOver(state))
                .AddTo(_lifetime);

        public void Dispose() => _selected.Dispose();

        public void Tap(Card card)
        {
            if (PlaysOf(card).Length > 0)
            {
                _selected.Value = _selected.Value == card ? null : card;
            }
        }

        public void PickUp(Card card)
        {
            _inFingers = card;
            _selected.Value = card;
        }

        public void PutBack()
        {
            _inFingers = null;
            _selected.Value = null;
        }

        public void Drop(Card card, Card onto)
        {
            _inFingers = null;
            var plays = PlaysOf(card);
            var play = plays.Length == 1 ? plays[0] : plays.FirstOrDefault(action => action.AttackCard == onto);
            if (play == null)
            {
                _selected.Value = plays.Length > 0 ? card : null;
                return;
            }

            _selected.Value = null;
            _match.Play(play);
        }

        private MatchAction[] PlaysOf(Card card) => _playback.ActionsOnceShown.CurrentValue.Where(action => action.Card == card).ToArray();

        private void StartOver(MatchState state)
        {
            if (state?.View.Hand.Contains(_inFingers) != true)
            {
                _inFingers = null;
            }

            _selected.Value = _inFingers;
        }
    }
}
