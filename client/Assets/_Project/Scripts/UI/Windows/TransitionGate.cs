using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.UI.Windows
{
    internal sealed class TransitionGate
    {
        private readonly Queue<UniTaskCompletionSource> _waiting = new();
        private bool _busy;

        public UniTask EnterAsync(CancellationToken cancellation)
        {
            if (cancellation.IsCancellationRequested)
            {
                return UniTask.FromCanceled(cancellation);
            }

            if (!_busy)
            {
                _busy = true;
                return UniTask.CompletedTask;
            }

            var turn = new UniTaskCompletionSource();
            _waiting.Enqueue(turn);
            return WaitForTurnAsync(turn, cancellation);
        }

        public void Exit()
        {
            while (_waiting.TryDequeue(out var next))
            {
                if (next.TrySetResult())
                {
                    return;
                }
            }

            _busy = false;
        }

        private static async UniTask WaitForTurnAsync(UniTaskCompletionSource turn, CancellationToken cancellation)
        {
            using (cancellation.Register(static state => ((UniTaskCompletionSource)state).TrySetCanceled(), turn))
            {
                await turn.Task;
            }
        }
    }
}
