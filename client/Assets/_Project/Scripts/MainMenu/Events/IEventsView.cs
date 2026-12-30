using Durak.Client.MainMenu.Play;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Events
{
    public interface IEventsView
    {
        Observable<int> PlayClicked { get; }
        void SetEventCount(int count);
        void ShowEvent(int index, GameObject picture, string title, string hint, long prize);
        void ShowOffer(int index, PlayOffer offer);
        void ShowTimeLeft(int index, string timeLeft);
        void ShowMessage(string message);
    }
}
