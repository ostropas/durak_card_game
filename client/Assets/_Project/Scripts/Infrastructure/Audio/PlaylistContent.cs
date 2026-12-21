using System;
using System.Collections.Generic;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class PlaylistContent : IEquatable<PlaylistContent>
    {
        private readonly string[] _trackKeys;

        private PlaylistContent(string[] trackKeys, float crossfadeSeconds)
        {
            _trackKeys = trackKeys;
            CrossfadeSeconds = crossfadeSeconds;
        }

        public IReadOnlyList<string> TrackKeys => _trackKeys;
        public float CrossfadeSeconds { get; }

        public static PlaylistContent From(MusicPlaylist playlist)
        {
            var tracks = playlist.Tracks;
            var keys = new string[tracks.Count];
            for (var i = 0; i < keys.Length; i++)
            {
                keys[i] = tracks[i].RuntimeKey.ToString();
            }

            return new PlaylistContent(keys, playlist.CrossfadeSeconds);
        }

        public bool Equals(PlaylistContent other)
        {
            if (other == null || other.CrossfadeSeconds != CrossfadeSeconds || other._trackKeys.Length != _trackKeys.Length)
            {
                return false;
            }

            for (var i = 0; i < _trackKeys.Length; i++)
            {
                if (other._trackKeys[i] != _trackKeys[i])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => Equals(obj as PlaylistContent);

        public override int GetHashCode() => HashCode.Combine(_trackKeys.Length, CrossfadeSeconds);
    }
}
