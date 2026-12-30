using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public sealed record NextMatchSearchState
    {
        public NextMatchSearchState(NextMatchStage stage, PublicProfile foundPlayer = null)
        {
            Stage = stage;
            FoundPlayer = foundPlayer;
        }

        public NextMatchStage Stage { get; }
        public PublicProfile FoundPlayer { get; }

        public static NextMatchSearchState Found(MatchSeat opponent) => opponent.IsBot
            ? new NextMatchSearchState(NextMatchStage.FoundBot)
            : new NextMatchSearchState(NextMatchStage.FoundPlayer, opponent.Player);
    }
}
