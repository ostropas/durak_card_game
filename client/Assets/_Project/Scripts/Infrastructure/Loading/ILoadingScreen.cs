using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Loading
{
    public interface ILoadingScreen : IProgress<float>
    {
        UniTask ShowLaunchAsync(CancellationToken cancellation);
        void Show();
        UniTask DarkenAsync(CancellationToken cancellation);
        void Hide();
    }
}
