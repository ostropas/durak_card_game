using LitMotion;
using LitMotion.Extensions;
using UnityEngine;

namespace Durak.Client.UI.Tutorial
{
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class TargetFrame : MonoBehaviour
    {
        private const float PulseSeconds = 0.65f;
        private const float FaintAlpha = 0.45f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private float _padding;

        private RectTransform _target;
        private MotionHandle _pulse;

        public RectTransform Rect => (RectTransform)transform;

        public void Show(RectTransform target)
        {
            StopPulse();
            _target = target;
            gameObject.SetActive(true);
            Follow();
        }

        public void Pulse(IMotionScheduler scheduler) =>
            _pulse = LMotion.Create(1f, FaintAlpha, PulseSeconds)
                .WithEase(Ease.InOutSine)
                .WithLoops(-1, LoopType.Yoyo)
                .WithScheduler(scheduler)
                .BindToAlpha(_group);

        public void Hide()
        {
            StopPulse();
            gameObject.SetActive(false);
        }

        private void LateUpdate() => Follow();

        private void Follow() => Rect.Cover(_target, _padding);

        private void StopPulse()
        {
            _pulse.TryCancel();
            _group.alpha = 1f;
        }

        private void OnDestroy() => _pulse.TryCancel();

        private void Reset() => _group = GetComponent<CanvasGroup>();
    }
}
