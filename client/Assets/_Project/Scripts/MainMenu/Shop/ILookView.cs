using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Shop
{
    public interface ILookView
    {
        Observable<Unit> ActionClicked { get; }

        void ShowLook(string look, LookKind kind, Sprite cardBack);
        void ShowFelt(Texture feltOrNullWhileLoading);
        void ShowAction(LookAction action);
        void SetActionEnabled(bool enabled);
    }
}
