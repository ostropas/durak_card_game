using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Randomness;
using Durak.Client.Core.Timing;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class Retries
    {
        private const int FirstPauseMilliseconds = 1_000;
        private const int LongestPauseMilliseconds = 30_000;

        private readonly TimeProvider _time;
        private readonly IRandom _random;

        public Retries(TimeProvider time, IRandom random)
        {
            _time = time;
            _random = random;
        }

        public async UniTask UntilDoneAsync(Func<CancellationToken, UniTask<bool>> tryOnce, CancellationToken cancellation)
        {
            var failures = 0;
            while (!await tryOnce(cancellation))
            {
                await PauseAsync(failures++, cancellation);
            }
        }

        public UniTask PauseAsync(int earlierFailures, CancellationToken cancellation) => _time.DelayAsync(PauseAfter(earlierFailures), cancellation);

        private TimeSpan PauseAfter(int earlierFailures)
        {
            var limit = LongestPauseMilliseconds;
            if (earlierFailures < 5)
            {
                limit = FirstPauseMilliseconds << earlierFailures;
            }

            var half = limit / 2;
            return TimeSpan.FromMilliseconds(half + _random.Next(half + 1));
        }
    }
}
