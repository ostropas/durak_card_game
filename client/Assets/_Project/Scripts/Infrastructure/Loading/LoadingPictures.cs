using System.Threading;
using Cysharp.Threading.Tasks;
using LitMotion;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Infrastructure.Loading
{
    [DisallowMultipleComponent]
    public sealed class LoadingPictures : MonoBehaviour
    {
        private const float StepSeconds = 0.16f;
        private const float GrowSeconds = 0.4f;
        private const float GlintSeconds = 0.8f;

        private const float GlintLeftOfName = -0.25f;
        private const float GlintRightOfName = 1.1f;

        // The steps of a launch stall single frames. On the game's clock a stall would swallow a part
        // of the motion, so a frame counts for no more than this.
        private const float LongestFrame = 1f / 30f;

        private static readonly int GlintAt = Shader.PropertyToID("_GlintAt");

        [SerializeField] private RectTransform[] _topToBottom;
        [SerializeField] private Image _name;

        private Material _glint;

        private float GrownAfter => (_topToBottom.Length - 1) * StepSeconds + GrowSeconds;

        public async UniTask EnterAsync(CancellationToken cancellation)
        {
            var end = GrownAfter + GlintSeconds;
            var seconds = 0f;
            Draw(seconds);
            while (seconds < end)
            {
                await UniTask.NextFrame(cancellation);
                seconds += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
                Draw(seconds);
            }
        }

        // A copy, because the Editor would save the place of the glint into the asset.
        private void Awake()
        {
            _glint = new Material(_name.material);
            _name.material = _glint;
        }

        private void Draw(float seconds)
        {
            for (var i = 0; i < _topToBottom.Length; i++)
            {
                var grown = EaseUtility.OutBack(Mathf.Clamp01((seconds - i * StepSeconds) / GrowSeconds));
                _topToBottom[i].localScale = new Vector3(grown, grown, 1f);
            }

            var swept = EaseUtility.InOutSine(Mathf.Clamp01((seconds - GrownAfter) / GlintSeconds));
            _glint.SetFloat(GlintAt, Mathf.Lerp(GlintLeftOfName, GlintRightOfName, swept));
        }

        private void OnDestroy() => Destroy(_glint);
    }
}
