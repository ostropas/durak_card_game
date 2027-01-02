using Durak.Contracts;

namespace Durak.Client.Gameplay.Tutorial
{
    public sealed record TutorialHint
    {
        public TutorialHint(TutorialStep step, MatchAction move = null)
        {
            Step = step;
            MoveOrNull = move;
        }

        public TutorialStep Step { get; }

        public MatchAction MoveOrNull { get; }

        public bool StopsTheGame =>
            Step is TutorialStep.Goal or TutorialStep.Trump or TutorialStep.Draw or TutorialStep.FreePlay or TutorialStep.EmptyDeck;
    }
}
