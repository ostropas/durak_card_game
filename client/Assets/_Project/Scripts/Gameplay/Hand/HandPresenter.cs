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
        private readonly MatchPlayback _playback;
        private readonly CardPlay _play;
        private readonly IScopeLifetime _lifetime;

        public HandPresenter(IHandView view, IMatchModel model, MatchPlayback playback, CardPlay play, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _play = play;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .CombineLatest(_model.State, _playback.ActionsOnceShown, _play.Selected, static (shown, latest, actions, selected) => (Cards: Arrange(shown, latest, actions, selected), shown?.Motion))
                .Subscribe(_view, static (hand, view) => view.Show(hand.Cards, hand.Motion ?? MatchMotion.Appear))
                .AddTo(_lifetime);

            _view.CardTapped
                .Subscribe(_play, static (card, play) => play.TapHandCard(card))
                .AddTo(_lifetime);
        }

        private static IReadOnlyList<HandCard> Arrange(MatchFrame shown, MatchState latest, IReadOnlyList<MatchAction> actions, Card selected)
        {
            if (shown == null || latest == null)
            {
                return Array.Empty<HandCard>();
            }

            var hand = shown.State.View.Hand;
            var playable = new HashSet<Card>(actions.Where(action => action.Card != null).Select(action => action.Card));
            var everyCardIsPlayable = playable.Count == hand.Length;
            var playablePose = everyCardIsPlayable ? HandCardPose.Resting : HandCardPose.Raised;
            return hand
                .OrderBy(card => card.Suit == latest.View.Trump.Suit)
                .ThenBy(card => card.Suit)
                .ThenBy(card => card.Rank)
                .Select(card => new HandCard(card, Pose(card)))
                .ToArray();

            HandCardPose Pose(Card card)
            {
                var isPlayedAlready = !latest.View.Hand.Contains(card);
                if (card == selected || isPlayedAlready)
                {
                    return HandCardPose.Selected;
                }

                return playable.Contains(card) ? playablePose : HandCardPose.Dimmed;
            }
        }
    }
}
