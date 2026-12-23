using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeTimeProvider : TimeProvider
    {
        private readonly List<Timer> _timers = new();
        private TimeSpan _now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public void Advance(TimeSpan time)
        {
            var end = _now + time;
            while (_timers.Where(timer => timer.Due <= end).OrderBy(timer => timer.Due).FirstOrDefault() is { } next)
            {
                _now = next.Due;
                next.Fire();
            }

            _now = end;
        }

        public override long GetTimestamp() => _now.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            if (period != Timeout.InfiniteTimeSpan)
            {
                throw new NotSupportedException("Only one-shot timers");
            }

            var timer = new Timer(this, callback, state);
            timer.Change(dueTime, period);
            return timer;
        }

        private sealed class Timer : ITimer
        {
            private readonly FakeTimeProvider _time;
            private readonly TimerCallback _callback;
            private readonly object _state;

            public Timer(FakeTimeProvider time, TimerCallback callback, object state)
            {
                _time = time;
                _callback = callback;
                _state = state;
            }

            public TimeSpan Due { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _time._timers.Remove(this);
                Due = _time._now + dueTime;
                _time._timers.Add(this);
                return true;
            }

            public void Fire()
            {
                _time._timers.Remove(this);
                _callback(_state);
            }

            public void Dispose() => _time._timers.Remove(this);

            public ValueTask DisposeAsync()
            {
                Dispose();
                return default;
            }
        }
    }
}
