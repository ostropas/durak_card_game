using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class AddressablesAudioClipLoader : IAudioClipLoader
    {
        public async UniTask<LoadedClip> LoadAsync(string key, CancellationToken cancellation)
        {
            var handle = Addressables.LoadAssetAsync<AudioClip>(key);
            try
            {
                var clip = await handle.ToUniTask(cancellationToken: cancellation);
                return new LoadedClip(clip, Disposable.Create(handle, static loaded => Addressables.Release(loaded)));
            }
            catch
            {
                Addressables.Release(handle);
                throw;
            }
        }
    }
}
