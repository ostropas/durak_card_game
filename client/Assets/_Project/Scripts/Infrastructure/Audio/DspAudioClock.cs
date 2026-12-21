using UnityEngine;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class DspAudioClock : IAudioClock
    {
        public double Now => AudioSettings.dspTime;
    }
}
