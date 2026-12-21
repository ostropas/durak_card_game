using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    // The fill is a 9-sliced sprite stretched by its anchor, so its rounded ends stay intact
    // where a Filled image would cut them off.
    [DisallowMultipleComponent]
    public sealed class ProgressBar : MonoBehaviour
    {
        [SerializeField] private RectTransform _fill;

        public void SetProgress(float progress)
        {
            var anchorMax = _fill.anchorMax;
            anchorMax.x = Mathf.Clamp01(progress);
            _fill.anchorMax = anchorMax;
        }
    }
}
