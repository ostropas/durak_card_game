using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Root.Tutorial
{
    public sealed class TutorialModel : IInitializable, IDisposable
    {
        private readonly ReactiveProperty<bool> _isOffered = new();
        private readonly ReactiveProperty<bool> _isRunning = new();
        private readonly IRealtimeClient _client;
        private readonly IScopeLifetime _lifetime;
        private bool _isSkipped;

        public TutorialModel(IRealtimeClient client, IScopeLifetime lifetime)
        {
            _client = client;
            _lifetime = lifetime;
        }

        public ReadOnlyReactiveProperty<bool> IsOffered => _isOffered;

        // The match found last is the tutorial, and it has not ended.
        public ReadOnlyReactiveProperty<bool> IsRunning => _isRunning;

        public void Initialize() =>
            _client.Received
                .Subscribe(this, static (envelope, tutorial) => tutorial.Handle(envelope))
                .AddTo(_lifetime);

        public void Dispose()
        {
            _isOffered.Dispose();
            _isRunning.Dispose();
        }

        public void SkipUntilNextLaunch()
        {
            _isSkipped = true;
            _isOffered.Value = false;
        }

        private void Handle(Envelope envelope)
        {
            switch (envelope.Type)
            {
                case MessageType.Welcome:
                    var welcome = ProtocolSerializer.Deserialize<Welcome>(envelope.Payload);
                    var hasAnotherMatch = welcome.ActiveMatchId != null && !welcome.IsTutorialActive;
                    _isOffered.Value = welcome.IsNewcomer && !hasAnotherMatch && !_isSkipped;
                    _isRunning.Value = welcome.IsTutorialActive;
                    break;
                case MessageType.MatchFound:
                    _isRunning.Value = ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload).IsTutorial;
                    break;
                case MessageType.MatchEnded:
                    _isOffered.Value = false;
                    _isRunning.Value = false;
                    break;
            }
        }
    }
}
