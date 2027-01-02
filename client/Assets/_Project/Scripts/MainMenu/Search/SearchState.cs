using Durak.Contracts;

namespace Durak.Client.MainMenu.Search
{
    public sealed record SearchState
    {
        public SearchState(SearchStage stage, PublicProfile foundPlayer = null, bool isForTutorial = false)
        {
            Stage = stage;
            FoundPlayer = foundPlayer;
            IsForTutorial = isForTutorial;
        }

        public SearchStage Stage { get; }
        public PublicProfile FoundPlayer { get; }
        public bool IsForTutorial { get; }

        public static SearchState Found(MatchSeat opponent) => opponent.IsBot
            ? new SearchState(SearchStage.FoundBot)
            : new SearchState(SearchStage.FoundPlayer, opponent.Player);
    }
}
