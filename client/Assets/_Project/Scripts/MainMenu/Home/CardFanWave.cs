using LitMotion;
using UnityEngine;

namespace Durak.Client.MainMenu.Home
{
    [DisallowMultipleComponent]
    public sealed class CardFanWave : MonoBehaviour
    {
        // The cover of the loading screen is still dark when the menu opens.
        private const float StartsAfter = 0.15f;
        private const float StepSeconds = 0.07f;
        private const float RiseSeconds = 0.45f;
        private const float RiseFrom = -140f;
        private const float GrowFrom = 0.6f;

        [SerializeField] private RectTransform[] _cards;

        private Leaf[] _leaves;
        private IMotionScheduler _scheduler;
        private int? _playedInFrame;

        public void Play(IMotionScheduler scheduler)
        {
            _leaves ??= Leaves();
            foreach (var leaf in _leaves)
            {
                leaf.Hide();
            }

            _scheduler = scheduler;
            _playedInFrame = Time.frameCount;
        }

        // The frame that opens the menu has also built its scene. A motion alive in the next update
        // would take that frame's whole length off its delay, so the wave starts after that update.
        private void LateUpdate()
        {
            if (_playedInFrame == null || _playedInFrame == Time.frameCount)
            {
                return;
            }

            _playedInFrame = null;
            for (var i = 0; i < _leaves.Length; i++)
            {
                _leaves[i].Rise(StartsAfter + i * StepSeconds, _scheduler);
            }
        }

        private Leaf[] Leaves()
        {
            var leaves = new Leaf[_cards.Length];
            for (var i = 0; i < _cards.Length; i++)
            {
                leaves[i] = new Leaf(_cards[i]);
            }

            return leaves;
        }

        private void OnDestroy()
        {
            if (_leaves == null)
            {
                return;
            }

            foreach (var leaf in _leaves)
            {
                leaf.Stop();
            }
        }

        private sealed class Leaf
        {
            private readonly RectTransform _card;
            private readonly Vector2 _place;
            private MotionHandle _rise;

            public Leaf(RectTransform card)
            {
                _card = card;
                _place = card.anchoredPosition;
            }

            public void Stop() => _rise.TryCancel();

            public void Hide()
            {
                Stop();
                _card.localScale = Vector3.zero;
            }

            public void Rise(float startsAfter, IMotionScheduler scheduler)
            {
                _rise = LMotion.Create(0f, 1f, RiseSeconds)
                    .WithDelay(startsAfter)
                    .WithEase(Ease.OutBack)
                    .WithScheduler(scheduler)
                    .WithImmediateBind(false)
                    .Bind(this, static (progress, leaf) => leaf.Follow(progress));
            }

            private void Follow(float progress)
            {
                _card.anchoredPosition = _place + (Vector2)(_card.localRotation * Vector3.up) * (RiseFrom * (1f - progress));
                _card.localScale = Vector3.one * Mathf.LerpUnclamped(GrowFrom, 1f, progress);
            }
        }
    }
}
