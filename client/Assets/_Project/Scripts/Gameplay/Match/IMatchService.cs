using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchService
    {
        void PlayAgain();
        void Play(MatchAction action);
        void Concede();
        void LeaveBeforeTheDeal();
    }
}
