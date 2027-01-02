using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Settings;
using LitMotion;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using VContainer;

namespace Durak.Client.Infrastructure.Loading
{
    [DisallowMultipleComponent]
    public sealed class LoadingScreen : MonoBehaviour, ILoadingScreen, ILoadingMessage
    {
        public const string MessageAddress = "LoadingMessage";

        private const float FadeSeconds = 0.3f;

        private const float FullyDarkAtProgress = 0.4f;

        // The project renders in linear colour space, where a black layer hides far less than its alpha says:
        // at 0.8 the scene under it is still seen at half its brightness. With this power the darkness seen
        // grows evenly with the fade.
        private const float LinearToSeen = 2.2f;

        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private CanvasGroup _content;
        [SerializeField] private CanvasGroup _shade;
        [SerializeField] private LoadingPictures _pictures;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _fade;
        private AsyncOperationHandle<GameObject> _message;
        private float _darkness;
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

        public UniTask ShowLaunchAsync(CancellationToken cancellation)
        {
            Show();
            return _settings.PerformanceMode.CurrentValue ? UniTask.CompletedTask : _pictures.EnterAsync(cancellation);
        }

        public async UniTask DarkenAsync(CancellationToken cancellation)
        {
            var coversTheScene = gameObject.activeSelf;
            StopFade();
            if (!coversTheScene)
            {
                _content.alpha = 0f;
                Shade(0f);
                gameObject.SetActive(true);
            }

            if (!_settings.PerformanceMode.CurrentValue)
            {
                _fade = LMotion.Create(_darkness, 1f, FadeSeconds * FullyDarkAtProgress)
                    .WithScheduler(_scheduler)
                    .Bind(this, static (darkness, screen) => screen.Shade(darkness));
                await _fade.ToUniTask(cancellation);
            }

            Fade(FullyDarkAtProgress);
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

        // The text is a prefab of its own: this one ships with the first scene and is on screen before TextMeshPro has its assets.
        public async UniTask ShowMessageAsync(string message, CancellationToken cancellation)
        {
            _message = Addressables.InstantiateAsync(MessageAddress, _content.transform);
            var instance = await _message.ToUniTask(cancellationToken: cancellation);
            instance.GetComponent<TMP_Text>().text = message;
        }

        public void HideMessage()
        {
            if (_message.IsValid())
            {
                Addressables.ReleaseInstance(_message);
            }
        }

        private void Fade(float progress)
        {
            var isDark = progress >= FullyDarkAtProgress;
            _content.alpha = isDark ? 0f : 1f;
            Shade(isDark
                ? 1f - (progress - FullyDarkAtProgress) / (1f - FullyDarkAtProgress)
                : progress / FullyDarkAtProgress);
            if (progress >= 1f)
            {
                gameObject.SetActive(false);
            }
        }

        private void Shade(float darkness)
        {
            _darkness = darkness;
            _shade.alpha = 1f - Mathf.Pow(1f - darkness, LinearToSeen);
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
            var from = _content.alpha > 0f ? 0f : FullyDarkAtProgress;
            _fade = LMotion.Create(from, 1f, FadeSeconds * (1f - from))
                .WithScheduler(_scheduler)
                .Bind(this, static (progress, screen) => screen.Fade(progress));
        }

        private void StopFade()
        {
            _hiddenInFrame = null;
            _fade.TryCancel();
        }

        private void OnDestroy()
        {
            _fade.TryCancel();
            HideMessage();
        }
    }
}
