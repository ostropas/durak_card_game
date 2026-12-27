#if UNITY_EDITOR
using System;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network.Recording
{
    public readonly struct RecordedMessage
    {
        public RecordedMessage(TimeSpan sincePrevious, Envelope envelope)
        {
            SincePrevious = sincePrevious;
            Envelope = envelope;
        }

        public TimeSpan SincePrevious { get; }
        public Envelope Envelope { get; }
    }
}
#endif
