using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Opponent;
using Durak.Client.Gameplay.Table;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Cards
{
    public sealed class CardBackPresenter : IInitializable
    {
        private readonly CardPool _cards;
        private readonly DeckView _deck;
        private readonly OpponentView _opponent;
        private readonly IProfileModel _profile;
        private readonly LookPictures _pictures;
        private readonly IScopeLifetime _lifetime;

        public CardBackPresenter(
            CardPool cards,
            DeckView deck,
            OpponentView opponent,
            IProfileModel profile,
            LookPictures pictures,
            IScopeLifetime lifetime)
        {
            _cards = cards;
            _deck = deck;
            _opponent = opponent;
            _profile = profile;
            _pictures = pictures;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _profile.Profile
                .Select(_pictures, static (profile, pictures) => pictures.Get(profile.CardBack).Picture)
                .DistinctUntilChanged()
                .Subscribe(this, static (cardBack, presenter) =>
                {
                    presenter._cards.SetCardBack(cardBack);
                    presenter._deck.SetCardBack(cardBack);
                    presenter._opponent.SetCardBack(cardBack);
                })
                .AddTo(_lifetime);
    }
}
