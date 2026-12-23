using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchService
    {
        void Join();
        void Play(MatchAction action);
    }
}
