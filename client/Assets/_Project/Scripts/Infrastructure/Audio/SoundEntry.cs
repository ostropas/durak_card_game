using System;
using System.Collections.Generic;
using UnityEngine;

namespace Durak.Client.Infrastructure.Audio
{
    [Serializable]
    public sealed class SoundEntry
    {
        [SerializeField] private SoundId _id;
        [SerializeField] private SoundGroup _group;
        [SerializeField, Min(0f)] private float _minIntervalSeconds;
        [SerializeField] private bool _ducksMusic;
        [SerializeField] private SoundVariant[] _variants = Array.Empty<SoundVariant>();

        public SoundEntry(SoundId id, SoundGroup group, float minIntervalSeconds, params SoundVariant[] variants)
            : this(id, group, minIntervalSeconds, false, variants)
        {
        }

        public SoundEntry(SoundId id, SoundGroup group, float minIntervalSeconds, bool ducksMusic, params SoundVariant[] variants)
        {
            _id = id;
            _group = group;
            _minIntervalSeconds = minIntervalSeconds;
            _ducksMusic = ducksMusic;
            _variants = variants;
        }

        public SoundId Id => _id;
        public SoundGroup Group => _group;
        public float MinIntervalSeconds => _minIntervalSeconds;
        public bool DucksMusic => _ducksMusic;
        public IReadOnlyList<SoundVariant> Variants => _variants;
    }
}
