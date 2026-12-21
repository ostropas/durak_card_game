using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Haptics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace Durak.Client.UI.Widgets
{
    [RequireComponent(typeof(Selectable))]
    [DisallowMultipleComponent]
    public sealed class ButtonFeedback : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Selectable _target;
        [SerializeField] private SoundId _sound = SoundId.Click;

        private IAudioService _audio;
        private IHapticsService _haptics;

        [Inject]
        public void Construct(IAudioService audio, IHapticsService haptics)
        {
            _audio = audio;
            _haptics = haptics;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_target.IsInteractable())
            {
                return;
            }

            _haptics.Tap();
            _audio.Play(_sound);
        }

        private void Reset() => _target = GetComponent<Selectable>();
    }
}
