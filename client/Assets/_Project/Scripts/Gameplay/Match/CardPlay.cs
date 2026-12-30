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
        private bool _hasOpponentChangedItsPlays;

        public CardPlay(IMatchModel model, MatchPlayback playback, IMatchService match, IScopeLifetime lifetime)
        {
            _model = model;
            _playback = playback;
            _match = match;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<Card> Selected => _selected;

        public void Initialize()
        {
            _model.State
                .Subscribe(this, static (state, play) => play.StartOver(state))
                .AddTo(_lifetime);

            _playback.Shown
                .Where(static shown => shown != null && ChangesWhatACardDoes(shown.State))
                .Subscribe(this, static (_, play) => play._hasOpponentChangedItsPlays = true)
                .AddTo(_lifetime);
        }

        public void Dispose() => _selected.Dispose();

        public void Tap(Card card)
        {
            if (_inFingers == null && PlaysOf(card).Length > 0)
            {
                _selected.Value = _selected.Value == card ? null : card;
            }
        }

        public void PickUp(Card card)
        {
            _inFingers = card;
            _hasOpponentChangedItsPlays = false;
            _selected.Value = card;
        }

        public void PutBack()
        {
            _inFingers = null;
            _selected.Value = null;
        }

        public void Drop(Card card, Card ontoOrNull, bool isOverTable)
        {
            _inFingers = null;
            var plays = PlaysOf(card);
            var play = _hasOpponentChangedItsPlays ? null : PlayMeantBy(plays, ontoOrNull, isOverTable);
            if (play == null)
            {
                _selected.Value = plays.Length > 0 ? card : null;
                return;
            }

            _selected.Value = null;
            _match.Play(play);
        }

        private static bool ChangesWhatACardDoes(MatchState state) =>
            state.EventsSincePrevious.Any(played =>
                played.Seat == state.OpponentSeat && played.Kind is MatchEventKind.CardTransferred or MatchEventKind.CardTakenBack);

        private static MatchAction PlayMeantBy(MatchAction[] plays, Card ontoOrNull, bool isOverTable)
        {
            if (plays.Length == 1)
            {
                return plays[0];
            }

            var saysWhichPlay = ontoOrNull != null || isOverTable;
            return saysWhichPlay ? plays.FirstOrDefault(action => action.AttackCard == ontoOrNull) : null;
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
