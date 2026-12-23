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
        private readonly IMatchService _match;
        private readonly IScopeLifetime _lifetime;

        public CardPlay(IMatchModel model, IMatchService match, IScopeLifetime lifetime)
        {
            _model = model;
            _match = match;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<Card> Selected => _selected;

        public void Initialize() =>
            _model.State
                .Subscribe(_selected, static (_, selected) => selected.Value = null)
                .AddTo(_lifetime);

        public void Dispose() => _selected.Dispose();

        public void TapHandCard(Card card)
        {
            var plays = _model.State.CurrentValue.AvailableActions.Where(action => action.Card == card).ToArray();
            switch (plays.Length)
            {
                case 0:
                    return;
                case 1:
                    _match.Play(plays[0]);
                    return;
                default:
                    _selected.Value = _selected.Value == card ? null : card;
                    return;
            }
        }

        public void TapTableCard(Card attackCard)
        {
            var play = _model.State.CurrentValue.AvailableActions.FirstOrDefault(action => IsPlayOfSelected(action) && action.AttackCard == attackCard);
            if (play != null)
            {
                _match.Play(play);
            }
        }

        private bool IsPlayOfSelected(MatchAction action) => _selected.Value != null && action.Card == _selected.Value;
    }
}
