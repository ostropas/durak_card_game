using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Table
{
    public sealed class TablePresenter : IInitializable
    {
        private readonly ITableView _view;
        private readonly IMatchModel _model;
        private readonly CardPlay _play;
        private readonly IScopeLifetime _lifetime;

        public TablePresenter(ITableView view, IMatchModel model, CardPlay play, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _play = play;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _model.State
                .CombineLatest(_play.Selected, static (state, selected) => Arrange(state, selected))
                .Subscribe(_view, static (cards, view) => view.Show(cards))
                .AddTo(_lifetime);

            _view.CardTapped
                .Subscribe(_play, static (card, play) => play.TapTableCard(card))
                .AddTo(_lifetime);
        }

        private static IReadOnlyList<TableCard> Arrange(MatchState state, Card selected)
        {
            if (state == null)
            {
                return Array.Empty<TableCard>();
            }

            return state.View.Table
                .Select(slot => new TableCard(slot.Attack, slot.Defense, IsTarget(slot.Attack)))
                .ToArray();

            bool IsTarget(Card attack) =>
                selected != null && state.AvailableActions.Any(action => action.Card == selected && action.AttackCard == attack);
        }
    }
}
