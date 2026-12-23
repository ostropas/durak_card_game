using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Hand
{
    public sealed class HandPresenter : IInitializable
    {
        private readonly IHandView _view;
        private readonly IMatchModel _model;
        private readonly CardPlay _play;
        private readonly IScopeLifetime _lifetime;

        public HandPresenter(IHandView view, IMatchModel model, CardPlay play, IScopeLifetime lifetime)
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
                .Subscribe(_play, static (card, play) => play.TapHandCard(card))
                .AddTo(_lifetime);
        }

        private static IReadOnlyList<HandCard> Arrange(MatchState state, Card selected)
        {
            if (state == null)
            {
                return Array.Empty<HandCard>();
            }

            var hand = state.View.Hand;
            var playable = new HashSet<Card>(state.AvailableActions.Where(action => action.Card != null).Select(action => action.Card));
            var everyCardIsPlayable = playable.Count == hand.Length;
            var playablePose = everyCardIsPlayable ? HandCardPose.Resting : HandCardPose.Raised;
            return hand
                .OrderBy(card => card.Suit == state.View.Trump.Suit)
                .ThenBy(card => card.Suit)
                .ThenBy(card => card.Rank)
                .Select(card => new HandCard(card, Pose(card)))
                .ToArray();

            HandCardPose Pose(Card card)
            {
                if (card == selected)
                {
                    return HandCardPose.Selected;
                }

                return playable.Contains(card) ? playablePose : HandCardPose.Dimmed;
            }
        }
    }
}
