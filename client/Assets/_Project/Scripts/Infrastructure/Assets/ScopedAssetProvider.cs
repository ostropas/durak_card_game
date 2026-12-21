using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;

namespace Durak.Client.Infrastructure.Assets
{
    public sealed class ScopedAssetProvider : IAssetProvider, IDisposable
    {
        private readonly List<AsyncOperationHandle> _handles = new();

        public async UniTask<T> LoadAsync<T>(string address, CancellationToken cancellation) where T : Object
        {
            var handle = Addressables.LoadAssetAsync<T>(address);
            _handles.Add(handle);
            return await handle.ToUniTask(cancellationToken: cancellation);
        }

        public void Dispose()
        {
            foreach (var handle in _handles)
            {
                Addressables.Release(handle);
            }

            _handles.Clear();
        }
    }
}
