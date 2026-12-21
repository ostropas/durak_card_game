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

        public void SetLevel(int level, float progress)
        {
            _level.SetText("LVL {0}", level);
            _progress.SetProgress(progress);
        }
    }
}
