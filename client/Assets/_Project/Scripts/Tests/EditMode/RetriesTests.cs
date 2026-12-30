using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class RetriesTests
    {
        private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);

        [Test]
        public void AFailedAttempt_IsRepeatedAfterALongerPauseEachTimeUntilOneSucceeds()
        {
            var time = new FakeTimeProvider();
            var attempts = 0;

            var retrying = TestRetries.On(time).UntilDoneAsync(_ => UniTask.FromResult(++attempts == 3), CancellationToken.None);
            Assert.That(attempts, Is.EqualTo(1));

            time.Advance(TestRetries.FirstPause - Moment);
            Assert.That(attempts, Is.EqualTo(1));
            time.Advance(Moment);
            Assert.That(attempts, Is.EqualTo(2));

            time.Advance(2 * TestRetries.FirstPause - Moment);
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(retrying.Status.IsCompleted(), Is.False);
            time.Advance(Moment);
            Assert.That(attempts, Is.EqualTo(3));
            Assert.That(retrying.Status.IsCompletedSuccessfully(), Is.True);
        }
    }
}
