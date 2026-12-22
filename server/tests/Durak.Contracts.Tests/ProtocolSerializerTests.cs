using MessagePack;

namespace Durak.Contracts.Tests;

public sealed class ProtocolSerializerTests
{
    // [1, 7, bin(8)] around Hello [3, "token"]. The client tests hold the same bytes.
    private const string HelloFrame = "93" + "01" + "07" + "C408" + "92" + "03" + "A5746F6B656E";

    [Fact]
    public void Serialize_WritesTheAgreedBytes()
    {
        var hello = ProtocolSerializer.Serialize(new Hello(3, "token"));

        var frame = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, hello));

        Assert.Equal(HelloFrame, Convert.ToHexString(frame));
    }

    [Fact]
    public void Deserialize_ReadsTheAgreedBytes()
    {
        var envelope = ProtocolSerializer.Deserialize<Envelope>(Convert.FromHexString(HelloFrame));

        Assert.Equal(MessageType.Hello, envelope.Type);
        Assert.Equal(7u, envelope.RequestId);
        Assert.Equal(new Hello(3, "token"), ProtocolSerializer.Deserialize<Hello>(envelope.Payload));
    }

    [Fact]
    public void Deserialize_IgnoresAFieldAppendedByANewerPeer()
    {
        var newerHello = Convert.FromHexString("93" + "03" + "A5746F6B656E" + "2A");

        Assert.Equal(new Hello(3, "token"), ProtocolSerializer.Deserialize<Hello>(newerHello));
    }

    [Theory]
    [InlineData("")]
    [InlineData("C0")]
    [InlineData("9301")]
    [InlineData("A5746F6B656E")]
    public void Deserialize_RejectsBytesThatAreNotTheMessage(string hex)
    {
        Assert.Throws<MessagePackSerializationException>(() => ProtocolSerializer.Deserialize<Envelope>(Convert.FromHexString(hex)));
    }

    [Fact]
    public void Hello_KeepsTheIdTokenOutOfItsText()
    {
        Assert.DoesNotContain("token-value", new Hello(3, "token-value").ToString(), StringComparison.Ordinal);
    }
}
