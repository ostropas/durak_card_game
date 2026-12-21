using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.Initialization
{
    public sealed class AddressablesInitializationStep : IInitializationStep
    {
        public async UniTask Run(CancellationToken cancellation)
        {
            var handle = Addressables.InitializeAsync(autoReleaseHandle: false);
            try
            {
                await handle.ToUniTask(cancellationToken: cancellation);
            }
            finally
            {
                Addressables.Release(handle);
            }
        }
    }
}
