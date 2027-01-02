using Durak.Client.UI.Tutorial;
using LitMotion;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Tutorial
{
    // A see-through copy of a card goes under a finger from the card to the place where it is played.
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class MoveDemonstration : MonoBehaviour
    {
        private const float LoopSeconds = 2.4f;
        private const float AppearedAt = 0.15f;
        private const float ArrivedAt = 0.68f;
        private const float DisappearedAt = 0.88f;
        private const float ShownWhenStill = 0.5f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _face;

        private RectTransform _from;
        private RectTransform _to;
        private MotionHandle _motion;

        public void Show(Sprite face, RectTransform from, RectTransform to)
        {
            _motion.TryCancel();
            _face.sprite = face;
            _from = from;
            _to = to;
            ((RectTransform)transform).Cover(from, padding: 0f);
            Pose(ShownWhenStill);
            gameObject.SetActive(true);
        }

        public void Repeat(IMotionScheduler scheduler) =>
            _motion = LMotion.Create(0f, 1f, LoopSeconds)
                .WithLoops(-1)
                .WithScheduler(scheduler)
                .Bind(this, static (time, demonstration) => demonstration.Pose(time));

        public void Hide()
        {
            _motion.TryCancel();
            gameObject.SetActive(false);
        }

        private void Pose(float time)
        {
            var way = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AppearedAt, ArrivedAt, time));
            transform.position = Vector3.Lerp(_from.position, _to.position, way);
            _group.alpha = Mathf.InverseLerp(0f, AppearedAt, time) * Mathf.InverseLerp(DisappearedAt, ArrivedAt, time);
        }

        private void OnDestroy() => _motion.TryCancel();

        private void Reset() => _group = GetComponent<CanvasGroup>();
    }
}
