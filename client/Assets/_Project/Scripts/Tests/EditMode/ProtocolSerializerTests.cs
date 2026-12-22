using Durak.Contracts;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ProtocolSerializerTests
    {
        // [1, 7, bin(8)] around Hello [3, "token"]. The server tests hold the same bytes.
        private static readonly byte[] HelloFrame =
        {
            0x93, 0x01, 0x07, 0xC4, 0x08, 0x92, 0x03, 0xA5, 0x74, 0x6F, 0x6B, 0x65, 0x6E
        };

        [Test]
        public void Serialize_WritesTheAgreedBytes()
        {
            var hello = ProtocolSerializer.Serialize(new Hello(3, "token"));

            var frame = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, hello));

            Assert.That(frame, Is.EqualTo(HelloFrame));
        }

        [Test]
        public void Deserialize_ReadsTheAgreedBytes()
        {
            var envelope = ProtocolSerializer.Deserialize<Envelope>(HelloFrame);

            Assert.That(envelope.Type, Is.EqualTo(MessageType.Hello));
            Assert.That(envelope.RequestId, Is.EqualTo(7));
            Assert.That(ProtocolSerializer.Deserialize<Hello>(envelope.Payload), Is.EqualTo(new Hello(3, "token")));
        }
    }
}
