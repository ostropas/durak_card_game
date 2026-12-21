using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.Audio
{
    [CreateAssetMenu(menuName = "Durak/Music Playlist", fileName = "Music_")]
    public sealed class MusicPlaylist : ScriptableObject
    {
        [SerializeField] private AssetReferenceT<AudioClip>[] _tracks = Array.Empty<AssetReferenceT<AudioClip>>();
        [SerializeField, Min(0f)] private float _crossfadeSeconds = 2f;

        public IReadOnlyList<AssetReferenceT<AudioClip>> Tracks => _tracks;
        public float CrossfadeSeconds => _crossfadeSeconds;

        public static MusicPlaylist Create(float crossfadeSeconds, params AssetReferenceT<AudioClip>[] tracks)
        {
            var playlist = CreateInstance<MusicPlaylist>();
            playlist._crossfadeSeconds = crossfadeSeconds;
            playlist._tracks = tracks;
            return playlist;
        }
    }
}
