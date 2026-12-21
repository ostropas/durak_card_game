using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Initialization
{
    public interface IInitializationStep
    {
        UniTask Run(CancellationToken cancellation);
    }
}
