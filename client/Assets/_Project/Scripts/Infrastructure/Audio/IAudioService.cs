using UnityEngine;

namespace Durak.Client.Infrastructure.Audio
{
    public interface IAudioService
    {
        void PlayEffect(AudioClip clip);
        void PlayMusic(AudioClip clip);
    }
}
