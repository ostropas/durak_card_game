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
        private readonly MatchPlayback _playback;
        private readonly CardPlay _play;
        private readonly IScopeLifetime _lifetime;

        public TablePresenter(ITableView view, MatchPlayback playback, CardPlay play, IScopeLifetime lifetime)
        {
            _view = view;
            _playback = playback;
            _play = play;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .CombineLatest(_playback.ActionsOnceShown, _play.Selected, static (shown, actions, selected) => (
                    Cards: Arrange(shown, actions, selected),
                    Transfer: OfferTransfer(actions, selected),
                    shown?.Motion))
                .Subscribe(_view, static (table, view) => view.Show(table.Cards, table.Transfer, table.Motion ?? MatchMotion.Appear))
                .AddTo(_lifetime);
        }

        private static IReadOnlyList<TableCard> Arrange(MatchFrame shown, IReadOnlyList<MatchAction> actions, Card selected)
        {
            if (shown == null)
            {
                return Array.Empty<TableCard>();
            }

            return shown.State.View.Table
                .Select(slot => new TableCard(slot.Attack, slot.Defense, IsTarget(slot.Attack)))
                .ToArray();

            bool IsTarget(Card attack) =>
                selected != null && actions.Any(action => action.Card == selected && action.AttackCard == attack);
        }

        private static TransferOffer? OfferTransfer(IReadOnlyList<MatchAction> actions, Card selected)
        {
            var transfers = actions.Where(static action => action.Kind == MatchActionKind.Transfer).ToArray();
            return transfers.Length == 0
                ? null
                : new TransferOffer(transfers[0].Card.Rank, transfers.Any(action => action.Card == selected));
        }
    }
}
