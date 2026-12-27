using Durak.Client.Infrastructure.Settings;
using LitMotion;
using UnityEngine;
using VContainer;

namespace Durak.Client.Infrastructure.Loading
{
    [DisallowMultipleComponent]
    public sealed class LoadingScreen : MonoBehaviour, ILoadingScreen
    {
        private const float FadeSeconds = 0.3f;

        private const float FullyDarkAtProgress = 0.4f;

        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private CanvasGroup _content;
        [SerializeField] private CanvasGroup _shade;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _fade;
        private int? _hiddenInFrame;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void Show()
        {
            StopFade();
            Report(0f);
            Fade(0f);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            StopFade();
            if (!gameObject.activeSelf || _settings.PerformanceMode.CurrentValue)
            {
                gameObject.SetActive(false);
                return;
            }

            _hiddenInFrame = Time.frameCount;
        }

        public void Report(float value)
        {
            _progressFill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        }

        private void Fade(float progress)
        {
            var isDark = progress >= FullyDarkAtProgress;
            _content.alpha = isDark ? 0f : 1f;
            _shade.alpha = isDark
                ? 1f - (progress - FullyDarkAtProgress) / (1f - FullyDarkAtProgress)
                : progress / FullyDarkAtProgress;
            if (progress >= 1f)
            {
                gameObject.SetActive(false);
            }
        }

        // The frame that hides the screen has also built the scene under it. A motion alive in the next
        // update would take that frame's whole length off the fade, so the fade starts after that update.
        private void LateUpdate()
        {
            if (_hiddenInFrame == null || _hiddenInFrame == Time.frameCount)
            {
                return;
            }

            _hiddenInFrame = null;
            _fade = LMotion.Create(0f, 1f, FadeSeconds)
                .WithScheduler(_scheduler)
                .Bind(this, static (progress, screen) => screen.Fade(progress));
        }

        private void StopFade()
        {
            _hiddenInFrame = null;
            _fade.TryCancel();
        }

        private void OnDestroy() => _fade.TryCancel();
    }
}
