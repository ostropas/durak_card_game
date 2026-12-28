using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.Gameplay.Result
{
    [DisallowMultipleComponent]
    public sealed class ResultView : MonoBehaviour, IResultView
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _details;
        [SerializeField] private TMP_Text _reward;
        [SerializeField] private UiButton _playAgain;
        [SerializeField] private UiButton _mainMenu;

        public Observable<Unit> PlayAgainClicked => _playAgain.Clicked;
        public Observable<Unit> MainMenuClicked => _mainMenu.Clicked;

        public void Show(string title, string details)
        {
            _title.text = title;
            _details.text = details;
            gameObject.SetActive(true);
        }

        public void ShowReward(string reward)
        {
            if (_reward)
            {
                _reward.text = reward;
            }
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
