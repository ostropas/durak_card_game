using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.UI.Windows
{
    public interface IWindowService
    {
        UniTask OpenAsync<TPresenter>(CancellationToken cancellation) where TPresenter : IWindowPresenter;

        void Close<TPresenter>() where TPresenter : IWindowPresenter;
    }
}
