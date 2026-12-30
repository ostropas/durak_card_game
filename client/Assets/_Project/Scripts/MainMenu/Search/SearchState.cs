using Durak.Contracts;

namespace Durak.Client.MainMenu.Search
{
    public sealed record SearchState
    {
        public SearchState(SearchStage stage, PublicProfile foundPlayer = null)
        {
            Stage = stage;
            FoundPlayer = foundPlayer;
        }

        public SearchStage Stage { get; }
        public PublicProfile FoundPlayer { get; }

        public static SearchState Found(MatchSeat opponent) => opponent.IsBot
            ? new SearchState(SearchStage.FoundBot)
            : new SearchState(SearchStage.FoundPlayer, opponent.Player);
    }
}
