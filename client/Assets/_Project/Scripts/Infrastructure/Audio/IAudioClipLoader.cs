using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Audio
{
    public interface IAudioClipLoader
    {
        UniTask<LoadedClip> LoadAsync(string key, CancellationToken cancellation);
    }
}
