using LitMotion;
using LitMotion.Extensions;
using UnityEngine;

namespace Durak.Client.UI.Tutorial
{
    [DisallowMultipleComponent]
    public sealed class TapFinger : MonoBehaviour
    {
        private const float TapSeconds = 0.65f;
        private const float TapDepth = 18f;

        [SerializeField] private RectTransform _finger;

        private MotionHandle _tap;

        public void Show()
        {
            _tap.TryCancel();
            _finger.anchoredPosition = Vector2.zero;
            gameObject.SetActive(true);
        }

        public void Tap(IMotionScheduler scheduler) =>
            _tap = LMotion.Create(0f, -TapDepth, TapSeconds)
                .WithEase(Ease.InOutSine)
                .WithLoops(-1, LoopType.Yoyo)
                .WithScheduler(scheduler)
                .BindToAnchoredPositionY(_finger);

        public void Hide()
        {
            _tap.TryCancel();
            gameObject.SetActive(false);
        }

        private void OnDestroy() => _tap.TryCancel();
    }
}
