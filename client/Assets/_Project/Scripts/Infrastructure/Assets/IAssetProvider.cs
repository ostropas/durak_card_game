using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Durak.Client.Infrastructure.Assets
{
    public interface IAssetProvider
    {
        UniTask<T> LoadAsync<T>(string address, CancellationToken cancellation) where T : Object;
    }
}
