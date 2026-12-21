using System;
using System.Collections.Generic;
using UnityEngine;

namespace Durak.Client.Infrastructure.Audio
{
    [CreateAssetMenu(menuName = "Durak/Sound Catalog", fileName = "SoundCatalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        [SerializeField] private SoundEntry[] _sounds = Array.Empty<SoundEntry>();

        public IReadOnlyList<SoundEntry> Sounds => _sounds;

        public static SoundCatalog Create(params SoundEntry[] sounds)
        {
            var catalog = CreateInstance<SoundCatalog>();
            catalog._sounds = sounds;
            return catalog;
        }
    }
}
