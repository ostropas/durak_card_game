using System;

namespace Durak.Client.Gameplay.Match
{
    public sealed class MatchFrame
    {
        public MatchFrame(MatchState state, MatchMotion motion, TimeSpan previousStaysFor)
        {
            State = state;
            Motion = motion;
            PreviousStaysFor = previousStaysFor;
        }

        public MatchState State { get; }
        public MatchMotion Motion { get; }
        public TimeSpan PreviousStaysFor { get; }
    }
}
