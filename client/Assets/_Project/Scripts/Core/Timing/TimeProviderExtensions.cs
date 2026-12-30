using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Core.Timing
{
    public static class TimeProviderExtensions
    {
        public static async UniTask DelayAsync(this TimeProvider time, TimeSpan delay, CancellationToken cancellation)
        {
            var elapsed = new UniTaskCompletionSource();
            using var timer = time.CreateTimer(
                static state => ((UniTaskCompletionSource)state).TrySetResult(), elapsed, delay, Timeout.InfiniteTimeSpan);
            await elapsed.Task.AttachExternalCancellation(cancellation);
        }
    }
}
