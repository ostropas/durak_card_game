using Durak.Contracts;
using Durak.Domain;
using Durak.Domain.Tests.Support;
using Durak.Matches.Tests.Support;
using MessagePack;

namespace Durak.Matches.Tests;

public sealed class MatchCommandTests
{
    [Fact]
    public void Read_KeepsTheRequestVersionAndCards()
    {
        var defend = Envelope(MessageType.Defend, new Defend(7, HostedDuel.Card("9♣"), HostedDuel.Card("Q♣")));
        var expected = new GameCommand.Defend(Cards.Card("9♣"), Cards.Card("Q♣"));

        Assert.Equal(new MatchCommand(3, 7, expected), MatchCommand.Read(defend));
    }

    [Fact]
    public void Read_TellsTheCommandsApart()
    {
        Assert.Equal(new GameCommand.Attack(Cards.Card("9♣")), MatchCommand.Read(Envelope(MessageType.Attack, new Attack(1, HostedDuel.Card("9♣")))).Command);
        Assert.Equal(new GameCommand.Transfer(Cards.Card("9♣")), MatchCommand.Read(Envelope(MessageType.Transfer, new Transfer(1, HostedDuel.Card("9♣")))).Command);
        Assert.Equal(new GameCommand.Take(), MatchCommand.Read(Envelope(MessageType.Take, new Take(1))).Command);
        Assert.Equal(new GameCommand.Done(), MatchCommand.Read(Envelope(MessageType.Done, new Done(1))).Command);
        Assert.Equal(new GameCommand.TakeBack(), MatchCommand.Read(Envelope(MessageType.TakeBack, new TakeBack(1))).Command);
    }

    [Fact]
    public void Read_RefusesACommandWithoutItsCard()
    {
        Assert.Throws<MessagePackSerializationException>(() => MatchCommand.Read(Envelope(MessageType.Attack, new Attack(1, null))));
        Assert.Throws<MessagePackSerializationException>(() => MatchCommand.Read(Envelope(MessageType.Defend, new Defend(1, null, HostedDuel.Card("9♣")))));
    }

    [Fact]
    public void Read_KeepsTheVersionOfATransferAndATakeBack()
    {
        Assert.Equal(7, MatchCommand.Read(Envelope(MessageType.Transfer, new Transfer(7, HostedDuel.Card("9♣")))).StateVersion);
        Assert.Equal(7, MatchCommand.Read(Envelope(MessageType.TakeBack, new TakeBack(7))).StateVersion);
    }

    [Fact]
    public void Read_RefusesAMessageThatIsNotAMatchCommand()
    {
        Assert.Throws<MessagePackSerializationException>(() => MatchCommand.Read(Envelope(MessageType.Hello, new Hello(1, "token"))));
    }

    private static Envelope Envelope<T>(MessageType type, T message)
    {
        return new Envelope(type, 3, ProtocolSerializer.Serialize(message));
    }
}
