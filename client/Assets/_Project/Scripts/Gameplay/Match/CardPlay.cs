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

        public CardPlay(IMatchModel model, MatchPlayback playback, IMatchService match, IScopeLifetime lifetime)
        {
            _model = model;
            _playback = playback;
            _match = match;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<Card> Selected => _selected;

        public void Initialize() =>
            _model.State.AsUnitObservable()
                .Merge(_match.PlayRejected)
                .Subscribe(_selected, static (_, selected) => selected.Value = null)
                .AddTo(_lifetime);

        public void Dispose() => _selected.Dispose();

        public void TapHandCard(Card card)
        {
            var plays = _playback.ActionsOnceShown.CurrentValue.Where(action => action.Card == card).ToArray();
            switch (plays.Length)
            {
                case 0:
                    return;
                case 1:
                    _selected.Value = card;
                    _match.Play(plays[0]);
                    return;
                default:
                    _selected.Value = _selected.Value == card ? null : card;
                    return;
            }
        }

        public void TapTableCard(Card attackCard)
        {
            var play = _playback.ActionsOnceShown.CurrentValue.FirstOrDefault(action => IsPlayOfSelected(action) && action.AttackCard == attackCard);
            if (play != null)
            {
                _match.Play(play);
            }
        }

        private bool IsPlayOfSelected(MatchAction action) => _selected.Value != null && action.Card == _selected.Value;
    }
}
