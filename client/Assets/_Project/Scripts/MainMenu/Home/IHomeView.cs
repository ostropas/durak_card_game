using Durak.Client.MainMenu.Play;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Home
{
    public interface IHomeView
    {
        Observable<int> TableRequested { get; }
        Observable<Unit> PlayClicked { get; }
        void SetTableCount(int count);
        void ShowTable(int index, long prize, bool locked, Sprite cardBack);
        void OpenAt(int index);
        void TurnTo(int index);
        void ShowOffer(PlayOffer offer);
    }
}
