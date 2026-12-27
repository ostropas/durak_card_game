#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Durak.Contracts;

namespace Durak.Client.Infrastructure.Network.Recording
{
    public static class MatchRecordingFile
    {
        public const string Extension = "durakmatch";

        public static void Append(BinaryWriter file, RecordedMessage message)
        {
            var envelope = ProtocolSerializer.Serialize(message.Envelope);
            file.Write(message.SincePrevious.Ticks);
            file.Write(envelope.Length);
            file.Write(envelope);
            file.Flush();
        }

        public static IReadOnlyList<RecordedMessage> Read(string path)
        {
            using var file = new BinaryReader(File.OpenRead(path));
            var messages = new List<RecordedMessage>();
            while (file.BaseStream.Position < file.BaseStream.Length)
            {
                var sincePrevious = TimeSpan.FromTicks(file.ReadInt64());
                var envelope = ProtocolSerializer.Deserialize<Envelope>(file.ReadBytes(file.ReadInt32()));
                messages.Add(new RecordedMessage(sincePrevious, envelope));
            }

            return messages;
        }
    }
}
#endif
