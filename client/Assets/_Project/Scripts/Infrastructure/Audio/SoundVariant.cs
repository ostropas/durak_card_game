using System;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.Audio
{
    [Serializable]
    public sealed class SoundVariant
    {
        [SerializeField] private AssetReferenceT<AudioClip> _clip;
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [SerializeField, Range(0.5f, 2f)] private float _pitch = 1f;

        public SoundVariant(AssetReferenceT<AudioClip> clip, float volume = 1f, float pitch = 1f)
        {
            _clip = clip;
            _volume = volume;
            _pitch = pitch;
        }

        public AssetReferenceT<AudioClip> Clip => _clip;
        public float Volume => _volume;
        public float Pitch => _pitch;
    }
}
