using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using R3;

namespace Durak.Client.Infrastructure.Initialization
{
    public sealed class FirstConnectionStep : IInitializationStep
    {
        private readonly IConnectionStatusModel _connection;
        private readonly ILoadingMessage _message;
        private readonly ITexts _texts;

        public FirstConnectionStep(IConnectionStatusModel connection, ILoadingMessage message, ITexts texts)
        {
            _connection = connection;
            _message = message;
            _texts = texts;
        }

        public async UniTask Run(CancellationToken cancellation)
        {
            if (_connection.Status.CurrentValue != ConnectionStatus.Connecting)
            {
                return;
            }

            await _message.ShowMessageAsync(_texts.Get(TextId.Connecting), cancellation);
            await _connection.Status.FirstAsync(static status => status != ConnectionStatus.Connecting, cancellation);
            _message.HideMessage();
        }
    }
}
