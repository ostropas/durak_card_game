using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Audio
{
    public sealed class UiSoundsStep : IInitializationStep, IDisposable
    {
        private readonly ISoundBank _bank;
        private readonly ILogger _logger;
        private IDisposable _loaded;

        public UiSoundsStep(ISoundBank bank, ILogger logger)
        {
            _bank = bank;
            _logger = logger;
        }

        public async UniTask Run(CancellationToken cancellation)
        {
            try
            {
                _loaded = await _bank.LoadAsync(SoundGroup.Ui, cancellation);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogException(exception);
            }
        }

        public void Dispose()
        {
            _loaded?.Dispose();
            _loaded = null;
        }
    }
}
