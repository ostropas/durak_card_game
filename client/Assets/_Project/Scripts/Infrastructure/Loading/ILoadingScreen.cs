using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Loading
{
    public interface ILoadingScreen : IProgress<float>
    {
        void Show();
        UniTask DarkenAsync(CancellationToken cancellation);
        void Hide();
    }
}
