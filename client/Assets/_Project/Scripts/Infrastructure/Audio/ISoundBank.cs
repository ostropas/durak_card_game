using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.Audio
{
    public interface ISoundBank
    {
        UniTask<IDisposable> LoadAsync(SoundGroup group, CancellationToken cancellation);
    }
}
