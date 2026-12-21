using System;
using UnityEngine;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class LoadedClip : IDisposable
    {
        private readonly IDisposable _release;

        public LoadedClip(AudioClip clip, IDisposable release)
        {
            Clip = clip;
            _release = release;
        }

        public AudioClip Clip { get; }

        public void Dispose() => _release.Dispose();
    }
}
