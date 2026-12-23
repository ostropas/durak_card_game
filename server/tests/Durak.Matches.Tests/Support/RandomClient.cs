using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class RandomClient(HostedDuel duel, PlayerId player, int seed)
{
    private const int DeckSize = 36;

    private readonly Random _choices = new(seed);

    public async Task<MatchView> PlayAsync()
    {
        var snapshot = await duel.SnapshotAsync(player);
        Assert.Equal(0, snapshot.StateVersion);

        var version = snapshot.StateVersion;
        var view = snapshot.View;
        PlayRandomAction(version, snapshot.AvailableActions);

        while (view.Phase != MatchPhase.Finished)
        {
            var envelope = await duel.NextAsync(player);
            if (envelope.Type == MessageType.CommandReply)
            {
                Assert.NotEqual(CommandOutcome.Rejected, ProtocolSerializer.Deserialize<CommandReply>(envelope.Payload).Outcome);
                continue;
            }

            Assert.Equal(MessageType.MatchUpdate, envelope.Type);
            var update = ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload);
            Assert.Equal(version + 1, update.StateVersion);

            version = update.StateVersion;
            view = update.View;
            Assert.Equal(view.CardCounts[view.Seat], view.Hand.Length);
            Assert.Equal(DeckSize, view.CardCounts.Sum() + view.DeckCount + view.DiscardCount + view.Table.Sum(slot => slot.Defense is null ? 1 : 2));
            PlayRandomAction(version, update.AvailableActions);
        }

        return view;
    }

    private void PlayRandomAction(int version, MatchAction[] actions)
    {
        if (actions.Length == 0)
        {
            return;
        }

        var action = actions[_choices.Next(actions.Length)];
        _ = action.Kind switch
        {
            MatchActionKind.Attack => duel.Send(player, MessageType.Attack, new Attack(version, action.Card)),
            MatchActionKind.Defend => duel.Send(player, MessageType.Defend, new Defend(version, action.AttackCard, action.Card)),
            MatchActionKind.Take => duel.Send(player, MessageType.Take, new Take(version)),
            MatchActionKind.Done => duel.Send(player, MessageType.Done, new Done(version)),
            _ => throw new InvalidOperationException($"Unknown action {action.Kind}."),
        };
    }
}
