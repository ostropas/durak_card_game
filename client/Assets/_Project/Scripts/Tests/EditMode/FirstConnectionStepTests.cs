using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Durak.Client.Tests.EditMode
{
    public sealed class FirstConnectionStepTests
    {
        private static readonly string Shown = $"show {FakeTexts.Text(TextId.Connecting)}";

        private FakeMessage _message;

        [SetUp]
        public void SetUp() => _message = new FakeMessage();

        [UnityTest]
        public IEnumerator Launch_SaysThatItIsConnecting_UntilTheFirstAttemptEnds(
            [Values(ConnectionStatus.Connected, ConnectionStatus.Retrying, ConnectionStatus.UpdateRequired)] ConnectionStatus end) => UniTask.ToCoroutine(async () =>
        {
            var connection = new FakeConnectionStatus(ConnectionStatus.Connecting);

            var launch = StepOver(connection).Run(CancellationToken.None);
            await UniTask.Yield();

            Assert.That(launch.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(_message.Steps, Is.EqualTo(new[] { Shown }));

            connection.Value.Value = end;
            await launch;

            Assert.That(_message.Steps, Is.EqualTo(new[] { Shown, "hide" }));
        });

        [UnityTest]
        public IEnumerator AppClosedDuringTheWait_CancelsTheLaunch() => UniTask.ToCoroutine(async () =>
        {
            using var app = new CancellationTokenSource();
            var connection = new FakeConnectionStatus(ConnectionStatus.Connecting);
            var launch = StepOver(connection).Run(app.Token);

            app.Cancel();
            connection.Value.Dispose();

            Assert.That(await launch.SuppressCancellationThrow(), Is.True);
        });

        [UnityTest]
        public IEnumerator ServerThatHasAnsweredAlready_NeedsNoMessage() => UniTask.ToCoroutine(async () =>
        {
            await StepOver(new FakeConnectionStatus(ConnectionStatus.Connected)).Run(CancellationToken.None);

            Assert.That(_message.Steps, Is.Empty);
        });

        private FirstConnectionStep StepOver(IConnectionStatusModel connection) => new(connection, _message, new FakeTexts());

        private sealed class FakeMessage : ILoadingMessage
        {
            public readonly List<string> Steps = new();

            public UniTask ShowMessageAsync(string message, CancellationToken cancellation)
            {
                Steps.Add($"show {message}");
                return UniTask.CompletedTask;
            }

            public void HideMessage() => Steps.Add("hide");
        }
    }
}
