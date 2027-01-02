using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Tutorial;
using Durak.Client.UI.Widgets;
using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using VContainer;

namespace Durak.Client.MainMenu.Tutorial
{
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class TutorialInviteView : MonoBehaviour, ITutorialInviteView
    {
        private const float FadeSeconds = 0.2f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private SpotlightView _spotlight;
        [SerializeField] private TapFinger _finger;
        [SerializeField] private RectTransform _play;
        [SerializeField] private UiButton _skip;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _fade;

        public Observable<Unit> SkipClicked => _skip.Clicked;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void Show()
        {
            gameObject.SetActive(true);
            _spotlight.Show(_play, isTargetTouchable: true);
            _finger.Show();
            if (_settings.PerformanceMode.CurrentValue)
            {
                return;
            }

            _spotlight.Pulse(_scheduler);
            _finger.Tap(_scheduler);
            _fade = LMotion.Create(0f, 1f, FadeSeconds).WithEase(Ease.OutQuad).WithScheduler(_scheduler).BindToAlpha(_group);
        }

        public void Hide()
        {
            _fade.TryComplete();
            _spotlight.Hide();
            _finger.Hide();
            gameObject.SetActive(false);
        }

        private void OnDestroy() => _fade.TryCancel();

        private void Reset() => _group = GetComponent<CanvasGroup>();
    }
}
