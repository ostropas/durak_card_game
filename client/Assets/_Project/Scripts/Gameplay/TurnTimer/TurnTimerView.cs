using Durak.Client.UI.Widgets;
using UnityEngine;

namespace Durak.Client.Gameplay.TurnTimer
{
    [DisallowMultipleComponent]
    public sealed class TurnTimerView : MonoBehaviour, ITurnTimerView
    {
        [SerializeField] private ProgressBar _player;
        [SerializeField] private ProgressBar _opponent;

        private ProgressBar _shown;

        public void Show(bool isPlayersTurn)
        {
            _shown = isPlayersTurn ? _player : _opponent;
            _player.gameObject.SetActive(isPlayersTurn);
            _opponent.gameObject.SetActive(!isPlayersTurn);
        }

        public void SetLeft(float share) => _shown.SetProgress(share);

        public void Hide()
        {
            _player.gameObject.SetActive(false);
            _opponent.gameObject.SetActive(false);
        }
    }
}
