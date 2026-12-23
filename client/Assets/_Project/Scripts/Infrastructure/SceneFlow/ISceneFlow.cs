using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Durak.Client.Infrastructure.SceneFlow
{
    public interface ISceneFlow
    {
        UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation);
        UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation);
    }
}
