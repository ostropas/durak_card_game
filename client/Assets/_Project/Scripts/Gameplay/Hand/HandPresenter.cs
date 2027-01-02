using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Tutorial;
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
        private readonly TutorialGuide _guide;
        private readonly IScopeLifetime _lifetime;

        public HandPresenter(IHandView view, IMatchModel model, MatchPlayback playback, CardPlay play, TutorialGuide guide, IScopeLifetime lifetime)
        {
            _view = view;
            _model = model;
            _playback = playback;
            _play = play;
            _guide = guide;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _playback.Shown
                .CombineLatest(
                    _model.State,
                    _playback.ActionsOnceShown,
                    _play.Selected,
                    _model.CardsBeingPlayed,
                    static (shown, latest, actions, selected, played) => (Cards: Arrange(shown, latest, actions, selected, played), shown?.Motion))
                .Subscribe(_view, static (hand, view) => view.Show(hand.Cards, hand.Motion ?? MatchMotion.Appear))
                .AddTo(_lifetime);

            _view.CardTapped
                .Subscribe(_play, static (card, play) => play.Tap(card))
                .AddTo(_lifetime);

            _view.CardPickedUp
                .Subscribe(_play, static (card, play) => play.PickUp(card))
                .AddTo(_lifetime);

            _view.CardPutBack
                .Subscribe(_play, static (_, play) => play.PutBack())
                .AddTo(_lifetime);

            _view.CardDropped
                .Subscribe(_play, static (drop, play) => play.Drop(drop.Card, drop.OntoOrNull, drop.IsOverTable))
                .AddTo(_lifetime);

            _guide.HintOrNull
                .Where(static hint => hint is { IsExplanation: true })
                .Subscribe(_view, static (_, view) => view.TakeFromFingers())
                .AddTo(_lifetime);
        }

        private static IReadOnlyList<HandCard> Arrange(
            MatchFrame shown,
            MatchState latest,
            IReadOnlyList<MatchAction> actions,
            Card selected,
            IReadOnlyList<Card> played)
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
                if (played.Contains(card) || !latest.View.Hand.Contains(card))
                {
                    return HandCardPose.Played;
                }

                if (!playable.Contains(card))
                {
                    return HandCardPose.Dimmed;
                }

                return card == selected ? HandCardPose.Selected : playablePose;
            }
        }
    }
}
