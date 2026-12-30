using System;
using Durak.Contracts;

namespace Durak.Client.Root.Tables
{
    public sealed class RunningEvent
    {
        private readonly long _answeredAt;

        public RunningEvent(CatalogEvent details, long answeredAt)
        {
            Details = details;
            _answeredAt = answeredAt;
        }

        public CatalogEvent Details { get; }

        public TimeSpan TimeLeft(TimeProvider time)
        {
            var left = TimeSpan.FromSeconds(Details.RemainingSeconds) - time.GetElapsedTime(_answeredAt);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }
}
