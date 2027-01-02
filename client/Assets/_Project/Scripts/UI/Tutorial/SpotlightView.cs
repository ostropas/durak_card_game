using LitMotion;
using UnityEngine;

namespace Durak.Client.UI.Tutorial
{
    // The dark parts take every touch meant for what they cover, so only the target and what lies above the spotlight answer.
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class SpotlightView : MonoBehaviour
    {
        // The dark ends under the middle of the frame's line, which hides the square corners of the hole.
        private const float HalfOfTheLine = 6f;

        [SerializeField] private TargetFrame _frame;
        [SerializeField] private RectTransform _above;
        [SerializeField] private RectTransform _below;
        [SerializeField] private RectTransform _left;
        [SerializeField] private RectTransform _right;
        [SerializeField, Tooltip("Clear. Takes the touches of a target that is only shown.")] private RectTransform _cover;

        public void Show(RectTransform target, bool isTargetTouchable)
        {
            _cover.gameObject.SetActive(!isTargetTouchable);
            gameObject.SetActive(true);
            _frame.Show(target);
            Surround();
        }

        public void Pulse(IMotionScheduler scheduler) => _frame.Pulse(scheduler);

        public void Hide()
        {
            _frame.Hide();
            gameObject.SetActive(false);
        }

        private void LateUpdate() => Surround();

        private void Surround()
        {
            var screen = ((RectTransform)transform).rect;
            var half = _frame.Rect.rect.size / 2f - Vector2.one * HalfOfTheLine;
            var center = (Vector2)_frame.Rect.localPosition;
            var min = Rect.PointToNormalized(screen, center - half);
            var max = Rect.PointToNormalized(screen, center + half);
            Stretch(_above, new Vector2(0f, max.y), Vector2.one);
            Stretch(_below, Vector2.zero, new Vector2(1f, min.y));
            Stretch(_left, new Vector2(0f, min.y), new Vector2(min.x, max.y));
            Stretch(_right, new Vector2(max.x, min.y), new Vector2(1f, max.y));
            Stretch(_cover, min, max);
        }

        private static void Stretch(RectTransform part, Vector2 min, Vector2 max)
        {
            part.anchorMin = min;
            part.anchorMax = max;
        }
    }
}
