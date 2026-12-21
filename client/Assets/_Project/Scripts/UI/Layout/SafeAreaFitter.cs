using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Durak.Client.UI.Layout
{
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class SafeAreaFitter : UIBehaviour
    {
        // Some Android devices report the display cutout a few frames after the first one.
        private const int RecheckFrames = 5;

        [SerializeField] private SafeAreaEdges _edges = SafeAreaEdges.All;

        private Rect _appliedSafeArea;
        private Vector2 _appliedScreenSize;
        private CancellationTokenSource _recheck;

        protected override void OnEnable()
        {
            base.OnEnable();
            Apply(force: true);
            _recheck = new CancellationTokenSource();
            RecheckOverNextFramesAsync(_recheck.Token).Forget();
        }

        protected override void OnDisable()
        {
            _recheck.Cancel();
            _recheck.Dispose();
            _recheck = null;
            base.OnDisable();
        }

        protected override void OnRectTransformDimensionsChange() => Apply(force: false);

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                Apply(force: false);
            }
        }

        private async UniTaskVoid RecheckOverNextFramesAsync(CancellationToken cancellation)
        {
            for (var frame = 0; frame < RecheckFrames; frame++)
            {
                if (await UniTask.NextFrame(cancellation).SuppressCancellationThrow())
                {
                    return;
                }

                Apply(force: false);
            }
        }

        private void Apply(bool force)
        {
            var safeArea = Screen.safeArea;
            var screenSize = new Vector2(Screen.width, Screen.height);
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                return;
            }

            if (!force && safeArea == _appliedSafeArea && screenSize == _appliedScreenSize)
            {
                return;
            }

            _appliedSafeArea = safeArea;
            _appliedScreenSize = screenSize;

            var anchors = SafeAreaAnchors.Compute(safeArea, screenSize, _edges);
            var rect = (RectTransform)transform;
            rect.anchorMin = anchors.Min;
            rect.anchorMax = anchors.Max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
