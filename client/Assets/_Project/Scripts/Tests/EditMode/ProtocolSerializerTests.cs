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

        // Neighbouring fields of one type hold different values, so a swapped key changes the result. The server tests hold the same bytes.
        private static readonly byte[] UpdateBytes =
        {
            0x95, 0x05,
            0x91, 0x95, 0x01, 0x03, 0x92, 0x0C, 0x00, 0x92, 0x09, 0x00, 0x09,
            0x9B, 0x02, 0x91, 0x92, 0x0C, 0x02, 0x94, 0x01, 0x06, 0x05, 0x04, 0x91, 0x92, 0x92, 0x09, 0x00, 0xC0, 0x92, 0x0E, 0x01, 0x07, 0x08, 0x03, 0x00, 0x01, 0xC0,
            0x92, 0x94, 0x01, 0x92, 0x0C, 0x03, 0x92, 0x09, 0x00, 0x00, 0x94, 0x05, 0xC0, 0xC0, 0x19,
            0x91, 0x93, 0x01, 0xCD, 0x46, 0x50, 0xCD, 0x75, 0x30
        };

        [Test]
        public void MatchUpdate_ReadsTheAgreedBytes()
        {
            var nineOfClubs = new Card(Rank.Nine, Suit.Clubs);

            var update = ProtocolSerializer.Deserialize<MatchUpdate>(UpdateBytes);

            Assert.That(update.StateVersion, Is.EqualTo(5));
            Assert.That(update.Events, Is.EqualTo(new[] { new MatchEvent(MatchEventKind.CardDefended, 3, new Card(Rank.Queen, Suit.Clubs), nineOfClubs, 9) }));
            Assert.That(update.AvailableActions, Is.EqualTo(new[]
            {
                new MatchAction(MatchActionKind.Defend, new Card(Rank.Queen, Suit.Spades), nineOfClubs),
                new MatchAction(MatchActionKind.TakeBack, null, null, 25)
            }));
            Assert.That(update.Clocks, Is.EqualTo(new[] { new SeatClock(1, 18_000, 30_000) }));

            var view = update.View;
            Assert.That(view.Seat, Is.EqualTo(2));
            Assert.That(view.Hand, Is.EqualTo(new[] { new Card(Rank.Queen, Suit.Hearts) }));
            Assert.That(view.CardCounts, Is.EqualTo(new[] { 1, 6, 5, 4 }));
            Assert.That(view.Table, Is.EqualTo(new[] { new TableSlot(nineOfClubs, null) }));
            Assert.That(view.Trump, Is.EqualTo(new Card(Rank.Ace, Suit.Diamonds)));
            Assert.That(view.DeckCount, Is.EqualTo(7));
            Assert.That(view.DiscardCount, Is.EqualTo(8));
            Assert.That(view.Attacker, Is.EqualTo(3));
            Assert.That(view.Defender, Is.EqualTo(0));
            Assert.That(view.Phase, Is.EqualTo(MatchPhase.Taking));
            Assert.That(view.Loser, Is.Null);
        }

        [Test]
        public void ProfileChanged_ReadsTheAgreedBytes()
        {
            var bytes = new byte[] { 0x98, 0xA5, 0x41, 0x6C, 0x69, 0x63, 0x65, 0xCF, 0x00, 0x00, 0x00, 0x01, 0x2A, 0x05, 0xF2, 0x00, 0xCD, 0x04, 0xD2, 0x07, 0x03, 0xCD, 0x02, 0x26, 0x04, 0x66 };

            Assert.That(
                ProtocolSerializer.Deserialize<ProfileChanged>(bytes),
                Is.EqualTo(new ProfileChanged("Alice", 5_000_000_000, 1234, 7, AvatarId.Dancer, Crystals: 550, LookId.FrostBack, LookId.NavyFelt)));
        }

        [Test]
        public void ProfileChanged_ReadsAnOlderServersMessage()
        {
            var bytes = new byte[] { 0x94, 0xA5, 0x41, 0x6C, 0x69, 0x63, 0x65, 0xCF, 0x00, 0x00, 0x00, 0x01, 0x2A, 0x05, 0xF2, 0x00, 0xCD, 0x04, 0xD2, 0x07 };

            Assert.That(
                ProtocolSerializer.Deserialize<ProfileChanged>(bytes),
                Is.EqualTo(new ProfileChanged("Alice", 5_000_000_000, 1234, 7, AvatarId.Gentleman, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt)));
        }

        [Test]
        public void Defend_WritesTheAgreedBytes()
        {
            var defend = new Defend(7, new Card(Rank.Nine, Suit.Clubs), new Card(Rank.Queen, Suit.Spades));

            Assert.That(ProtocolSerializer.Serialize(defend), Is.EqualTo(new byte[] { 0x93, 0x07, 0x92, 0x09, 0x00, 0x92, 0x0C, 0x03 }));
        }

        [Test]
        public void Transfer_WritesTheAgreedBytes() =>
            Assert.That(
                ProtocolSerializer.Serialize(new Transfer(7, new Card(Rank.Queen, Suit.Spades))),
                Is.EqualTo(new byte[] { 0x92, 0x07, 0x92, 0x0C, 0x03 }));

        [Test]
        public void TakeBack_WritesTheAgreedBytes() =>
            Assert.That(ProtocolSerializer.Serialize(new TakeBack(7)), Is.EqualTo(new byte[] { 0x91, 0x07 }));

        [Test]
        public void QueueJoin_WritesTheAgreedBytes()
        {
            Assert.That(ProtocolSerializer.Serialize(new QueueJoin(5, WantsTutorial: true)), Is.EqualTo(new byte[] { 0x92, 0x05, 0xC3 }));
            Assert.That(ProtocolSerializer.Serialize(new QueueJoin()), Is.EqualTo(new byte[] { 0x92, 0xC0, 0xC2 }));
        }

        [Test]
        public void QueueRefused_ReadsTheAgreedBytes() =>
            Assert.That(
                ProtocolSerializer.Deserialize<QueueRefused>(new byte[] { 0x91, 0x02 }),
                Is.EqualTo(new QueueRefused(QueueRefusalReason.NotEnoughCoins)));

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
