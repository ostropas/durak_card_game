using Durak.Contracts;
using Durak.Domain;
using MessagePack;

namespace Durak.Matches;

public sealed record MatchCommand(uint RequestId, int StateVersion, GameCommand Command)
{
    public static MatchCommand Read(Envelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        switch (envelope.Type)
        {
            case MessageType.Attack:
                var attack = ProtocolSerializer.Deserialize<Attack>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, attack.StateVersion, new GameCommand.Attack(ReadCard(attack.Card)));

            case MessageType.Defend:
                var defend = ProtocolSerializer.Deserialize<Defend>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, defend.StateVersion, new GameCommand.Defend(ReadCard(defend.AttackCard), ReadCard(defend.Card)));

            case MessageType.Transfer:
                var transfer = ProtocolSerializer.Deserialize<Transfer>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, transfer.StateVersion, new GameCommand.Transfer(ReadCard(transfer.Card)));

            case MessageType.Take:
                var take = ProtocolSerializer.Deserialize<Take>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, take.StateVersion, new GameCommand.Take());

            case MessageType.Done:
                var done = ProtocolSerializer.Deserialize<Done>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, done.StateVersion, new GameCommand.Done());

            case MessageType.TakeBack:
                var takeBack = ProtocolSerializer.Deserialize<TakeBack>(envelope.Payload);
                return new MatchCommand(envelope.RequestId, takeBack.StateVersion, new GameCommand.TakeBack());

            default:
                throw new MessagePackSerializationException($"{envelope.Type} is not a match command.");
        }
    }

    private static Domain.Card ReadCard(Contracts.Card? card)
    {
        return card?.ToDomain() ?? throw new MessagePackSerializationException("The command names no card.");
    }
}
