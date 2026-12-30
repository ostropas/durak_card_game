using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.UI.Widgets;
using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Windows
{
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class WindowFrame : MonoBehaviour
    {
        public const float ShowSeconds = 0.2f;
        public const float HideSeconds = 0.15f;

        private const float HiddenScale = 0.92f;

        [SerializeField] private Canvas _canvas;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button _scrim;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private UiButton _close;
        [SerializeField] private SoundId _openSound = SoundId.WindowOpen;
        [SerializeField] private SoundId _closeSound = SoundId.WindowClose;

        private MotionHandle _fade;
        private MotionHandle _scale;

        public Observable<Unit> CloseRequested =>
            _scrim.onClick.AsObservable(destroyCancellationToken).Merge(_close.Clicked).Where(this, static (_, frame) => frame.IsClosable);

        public SoundId OpenSound => _openSound;
        public SoundId CloseSound => _closeSound;

        public bool IsShown => gameObject.activeSelf;

        public bool IsClosable { get; private set; } = true;

        public bool IsInteractable => _group.interactable;

        public int SortingOrder => _canvas.sortingOrder;

        public void SetClosable(bool closable)
        {
            IsClosable = closable;
            _close.gameObject.SetActive(closable);
        }

        public void HideImmediately()
        {
            StopMotion();
            gameObject.SetActive(false);
        }

        public async UniTask ShowAsync(int sortingOrder, bool animate, IMotionScheduler scheduler, CancellationToken cancellation)
        {
            StopMotion();
            _group.interactable = false;
            gameObject.SetActive(true);
            // After SetActive: a nested canvas that has never been active drops overrideSorting and sortingOrder set before it first activates.
            ApplySortingOrder(sortingOrder);
            if (animate)
            {
                await Animate(0f, 1f, Vector3.one * HiddenScale, Vector3.one, ShowSeconds, Ease.OutBack, scheduler, cancellation);
            }

            _group.alpha = 1f;
            _panel.localScale = Vector3.one;
            _group.interactable = true;
        }

        public async UniTask HideAsync(bool animate, IMotionScheduler scheduler, CancellationToken cancellation)
        {
            StopMotion();
            _group.interactable = false;
            if (animate)
            {
                await Animate(_group.alpha, 0f, _panel.localScale, Vector3.one * HiddenScale, HideSeconds, Ease.InQuad, scheduler, cancellation);
            }

            gameObject.SetActive(false);
        }

        private UniTask Animate(
            float fromAlpha,
            float toAlpha,
            Vector3 fromScale,
            Vector3 toScale,
            float seconds,
            Ease scaleEase,
            IMotionScheduler scheduler,
            CancellationToken cancellation)
        {
            _group.alpha = fromAlpha;
            _panel.localScale = fromScale;
            _fade = LMotion.Create(fromAlpha, toAlpha, seconds).WithEase(Ease.OutQuad).WithScheduler(scheduler).BindToAlpha(_group);
            _scale = LMotion.Create(fromScale, toScale, seconds).WithEase(scaleEase).WithScheduler(scheduler).BindToLocalScale(_panel);
            return UniTask.WhenAll(_fade.ToUniTask(cancellation), _scale.ToUniTask(cancellation));
        }

        private void ApplySortingOrder(int order)
        {
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = order;
        }

        private void StopMotion()
        {
            _fade.TryCancel();
            _scale.TryCancel();
        }

        private void OnDestroy() => StopMotion();
    }
}
