using TMPro;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class PlayerHeader : MonoBehaviour, IPlayerHeaderView
    {
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _level;
        [SerializeField] private ProgressBar _progress;

        public void SetName(string playerName) => _name.SetText(playerName);

        public void SetLevel(string level, float progress)
        {
            _level.text = level;
            _progress.SetProgress(progress);
        }
    }
}
