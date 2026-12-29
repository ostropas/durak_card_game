using Durak.Contracts;

namespace Durak.Matches.Tests.Support;

internal sealed class RandomClient(Func<Task<Envelope>> receive, Action<Envelope> send, int seed)
{
    private const int DeckSize = 36;

    private readonly Random _choices = new(seed);

    public int TakeBacks { get; private set; }

    public async Task<(MatchFound Match, MatchView End)> PlayAsync()
    {
        var match = Read<MatchFound>(MessageType.MatchFound, await ReceivePastLateRepliesAsync());
        send(Write(MessageType.TableReady, new TableReady(match.MatchId)));
        var snapshot = Read<MatchSnapshot>(MessageType.MatchSnapshot, await ReceivePastLateRepliesAsync());
        Assert.Equal(0, snapshot.StateVersion);

        var version = snapshot.StateVersion;
        var view = snapshot.View;
        PlayRandomAction(version, snapshot.AvailableActions);

        while (view.Phase != MatchPhase.Finished)
        {
            var envelope = await receive();
            if (envelope.Type == MessageType.CommandReply)
            {
                // Finished: the opponent's last move can end the match while a take-back is on its way.
                Assert.Contains(ProtocolSerializer.Deserialize<CommandReply>(envelope.Payload).Reason, new RejectionReason?[] { null, RejectionReason.GameFinished });
                continue;
            }

            if (envelope.Type == MessageType.ProfileChanged)
            {
                TakeBacks++;
                continue;
            }

            var update = Read<MatchUpdate>(MessageType.MatchUpdate, envelope);
            Assert.Equal(version + 1, update.StateVersion);

            version = update.StateVersion;
            view = update.View;
            Assert.Equal(view.CardCounts[view.Seat], view.Hand.Length);
            Assert.Equal(DeckSize, view.CardCounts.Sum() + view.DeckCount + view.DiscardCount + view.Table.Sum(slot => slot.Defense is null ? 1 : 2));
            PlayRandomAction(version, update.AvailableActions);
        }

        return (match, view);
    }

    private async Task<Envelope> ReceivePastLateRepliesAsync()
    {
        var envelope = await receive();
        while (envelope.Type == MessageType.CommandReply)
        {
            // The answer to a command that crossed the end of the last match can come after the next one is found.
            envelope = await receive();
        }

        return envelope;
    }

    private static T Read<T>(MessageType type, Envelope envelope)
    {
        Assert.Equal(type, envelope.Type);
        return ProtocolSerializer.Deserialize<T>(envelope.Payload);
    }

    private static Envelope Write<T>(MessageType type, T message)
    {
        return new Envelope(type, 1, ProtocolSerializer.Serialize(message));
    }

    private void PlayRandomAction(int version, MatchAction[] actions)
    {
        if (actions.Length == 0)
        {
            return;
        }

        var action = actions[_choices.Next(actions.Length)];
        send(action.Kind switch
        {
            MatchActionKind.Attack => Write(MessageType.Attack, new Attack(version, action.Card)),
            MatchActionKind.Defend => Write(MessageType.Defend, new Defend(version, action.AttackCard, action.Card)),
            MatchActionKind.Transfer => Write(MessageType.Transfer, new Transfer(version, action.Card)),
            MatchActionKind.Take => Write(MessageType.Take, new Take(version)),
            MatchActionKind.Done => Write(MessageType.Done, new Done(version)),
            MatchActionKind.TakeBack => Write(MessageType.TakeBack, new TakeBack(version)),
            _ => throw new InvalidOperationException($"Unknown action {action.Kind}."),
        });
    }
}
