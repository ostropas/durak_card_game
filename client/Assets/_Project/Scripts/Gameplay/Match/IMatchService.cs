using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Match
{
    public interface IMatchService
    {
        Observable<Unit> PlayRejected { get; }
        void Join();
        void Play(MatchAction action);
        void Concede();
        void LeaveBeforeTheDeal();
    }
}
