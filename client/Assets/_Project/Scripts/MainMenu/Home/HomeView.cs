using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Home
{
    [DisallowMultipleComponent]
    public sealed class HomeView : MonoBehaviour, IHomeView
    {
        [SerializeField] private UiButton _quickMatch;
        [SerializeField] private TMP_Text _quickMatchCaption;
        [SerializeField] private UiButton _changeRules;

        public Observable<Unit> QuickMatchClicked => _quickMatch.Clicked;
        public Observable<Unit> ChangeRulesClicked => _changeRules.Clicked;

        public void ShowQuickMatch(string caption, bool available)
        {
            _quickMatchCaption.text = caption;
            _quickMatch.SetInteractable(available);
        }
    }
}
