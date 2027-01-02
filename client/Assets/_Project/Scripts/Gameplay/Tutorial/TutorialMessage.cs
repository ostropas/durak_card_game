using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.Gameplay.Tutorial
{
    [DisallowMultipleComponent]
    public sealed class TutorialMessage : MonoBehaviour
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _body;
        [SerializeField] private GameObject _instruction;
        [SerializeField] private TMP_Text _instructionText;
        [SerializeField] private UiButton _next;
        [SerializeField] private TMP_Text _nextLabel;

        public Observable<Unit> NextClicked => _next.Clicked;

        public void Show(string title, string body, string whatToDo, bool isExplanation)
        {
            _title.text = title;
            _body.text = body;
            _instructionText.text = whatToDo;
            _nextLabel.text = whatToDo;
            _instruction.SetActive(!isExplanation);
            _next.gameObject.SetActive(isExplanation);
        }
    }
}
