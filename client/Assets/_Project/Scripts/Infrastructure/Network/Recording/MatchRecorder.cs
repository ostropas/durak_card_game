#if UNITY_EDITOR
using System;
using System.IO;
using Durak.Client.Core.Lifetime;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.Network.Recording
{
    public sealed class MatchRecorder : IInitializable, IDisposable
    {
        private readonly IRealtimeClient _client;
        private readonly TimeProvider _time;
        private readonly IScopeLifetime _lifetime;
        private readonly string _directory;
        private BinaryWriter _file;
        private Guid? _matchId;
        private long _previousAt;

        public MatchRecorder(IRealtimeClient client, TimeProvider time, IScopeLifetime lifetime, string directory)
        {
            _client = client;
            _time = time;
            _lifetime = lifetime;
            _directory = directory;
        }

        public void Initialize() =>
            _client.Received
                .Subscribe(this, static (envelope, recorder) => recorder.Record(envelope))
                .AddTo(_lifetime);

        public void Dispose() => _file?.Dispose();

        private void Record(Envelope envelope)
        {
            if (envelope.Type == MessageType.MatchFound)
            {
                StartFileOf(ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload).MatchId);
            }

            if (_file == null || !IsShownAtTheTable(envelope.Type))
            {
                return;
            }

            MatchRecordingFile.Append(_file, new RecordedMessage(_time.GetElapsedTime(_previousAt), envelope));
            _previousAt = _time.GetTimestamp();
        }

        private void StartFileOf(Guid matchId)
        {
            if (_matchId == matchId)
            {
                return;
            }

            _file?.Dispose();
            Directory.CreateDirectory(_directory);
            var shortId = matchId.ToString("N").Substring(0, 8);
            var name = $"{DateTime.Now:yyyyMMdd-HHmmss}-{shortId}.{MatchRecordingFile.Extension}";
            _file = new BinaryWriter(File.Create(Path.Combine(_directory, name)));
            _matchId = matchId;
            _previousAt = _time.GetTimestamp();
        }

        private static bool IsShownAtTheTable(MessageType type) =>
            type is MessageType.MatchFound or MessageType.MatchSnapshot or MessageType.MatchUpdate or MessageType.SeatStatusChanged or MessageType.MatchEnded;
    }
}
#endif
