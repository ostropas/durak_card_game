using Durak.Contracts;
using Durak.Domain;
using Durak.Domain.Tests.Support;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchHostTests
{
    private const string AliceHand = "6♦ 9♣ 10♣ 9♠ 10♠ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";

    private readonly object _phone = new();

    [Fact]
    public async Task Snapshot_ShowsAPlayerOnlyTheirOwnHand()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦");

        var alice = await duel.SnapshotAsync(Alice);
        var bob = await duel.SnapshotAsync(Bob);

        Assert.Equal(0, alice.View.Seat);
        Assert.Equal(Hand(AliceHand), alice.View.Hand);
        Assert.Equal(1, bob.View.Seat);
        Assert.Equal(Hand(BobHand), bob.View.Hand);
        Assert.Equal([6, 6], bob.View.CardCounts);
        Assert.Equal(Card("A♦"), bob.View.Trump);
        Assert.Equal(3, bob.View.DeckCount);
        Assert.Equal(0, bob.View.Attacker);
        Assert.Equal(1, bob.View.Defender);
        Assert.Empty(bob.AvailableActions);
        Assert.Contains(new MatchAction(MatchActionKind.Attack, Card("9♣"), null), alice.AvailableActions);
    }

    [Fact]
    public async Task AcceptedCommand_IsAnsweredAndReachesEveryPlayer()
    {
        var duel = await DealAndSkipSnapshots();

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")), requestId: 42);

        var reply = await duel.NextAsync(Alice);
        Assert.Equal(42u, reply.RequestId);
        Assert.Equal(new CommandReply(CommandOutcome.Accepted, null), ProtocolSerializer.Deserialize<CommandReply>(reply.Payload));

        var alice = await duel.UpdateAsync(Alice);
        var bob = await duel.UpdateAsync(Bob);
        Assert.Equal(1, alice.StateVersion);
        Assert.Equal(5, alice.View.Hand.Length);
        Assert.Equal(1, bob.StateVersion);
        Assert.Equal(6, bob.View.Hand.Length);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], bob.Events);
        Assert.Equal([new Contracts.TableSlot(Card("9♣"), null)], bob.View.Table);
        Assert.Contains(new MatchAction(MatchActionKind.Defend, Card("Q♣"), Card("9♣")), bob.AvailableActions);
        Assert.Contains(new MatchAction(MatchActionKind.Take, null, null), bob.AvailableActions);
    }

    [Fact]
    public async Task TransferredAttack_ReachesEveryPlayerWithTheRolesChanged()
    {
        var duel = Deal(AliceHand, bob: "7♦ 9♥ Q♣ K♣ Q♠ K♠", stock: "7♥ 8♥ A♦");
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.ReplyAsync(Alice);
        await duel.UpdateAsync(Alice);
        var attack = await duel.UpdateAsync(Bob);

        duel.Send(Bob, MessageType.Transfer, new Transfer(1, Card("9♥")));

        Assert.Contains(new MatchAction(MatchActionKind.Transfer, Card("9♥"), null), attack.AvailableActions);
        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Bob)).Outcome);
        var alice = await duel.UpdateAsync(Alice);
        var bob = await duel.UpdateAsync(Bob);
        Assert.All([alice, bob], update =>
        {
            Assert.Equal([new MatchEvent(MatchEventKind.CardTransferred, 1, Card("9♥"), null, 0)], update.Events);
            Assert.Equal((1, 0), (update.View.Attacker, update.View.Defender));
            Assert.Equal([new SeatClock(0, 30_000, 30_000)], update.Clocks);
        });
        Assert.Contains(new MatchAction(MatchActionKind.Take, null, null), alice.AvailableActions);
        Assert.DoesNotContain(new MatchAction(MatchActionKind.Take, null, null), bob.AvailableActions);
    }

    [Fact]
    public async Task RepeatedCommand_IsStaleAndChangesNothing()
    {
        var duel = await DealAndSkipSnapshots();

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        duel.Send(Alice, MessageType.Attack, new Attack(1, Card("9♠")));

        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Equal(1, (await duel.UpdateAsync(Alice)).StateVersion);
        Assert.Equal(new CommandReply(CommandOutcome.Stale, null), await duel.ReplyAsync(Alice));
        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Equal(2, (await duel.UpdateAsync(Alice)).StateVersion);
    }

    [Fact]
    public async Task IllegalCommand_IsRejectedWithTheReasonAndKeepsTheVersion()
    {
        var duel = await DealAndSkipSnapshots();

        duel.Send(Bob, MessageType.Attack, new Attack(0, Card("7♦")));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("7♦")));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));

        Assert.Equal(new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.NotYourTurn), await duel.ReplyAsync(Bob));
        Assert.Equal(new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.CardNotInHand), await duel.ReplyAsync(Alice));
        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    [Fact]
    public async Task Stranger_IsRejectedAndSeesNothingOfTheMatch()
    {
        var stranger = new PlayerId(new Guid(3, 0, 0, new byte[8]));
        var duel = await DealAndSkipSnapshots();

        duel.Send(stranger, MessageType.Attack, new Attack(0, Card("9♣")));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));

        Assert.Equal(new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.NotSeated), await duel.ReplyAsync(stranger));
        await duel.UpdateAsync(Bob);
        Assert.True(duel.HasNoMessages(stranger));
    }

    [Fact]
    public async Task DrawnCards_AreACountForTheOpponent()
    {
        var duel = await DealAndSkipSnapshots();

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        duel.Send(Bob, MessageType.Defend, new Defend(1, Card("9♣"), Card("Q♣")));
        duel.Send(Alice, MessageType.Done, new Done(2));

        await duel.UpdateAsync(Bob);
        await duel.ReplyAsync(Bob);
        await duel.UpdateAsync(Bob);
        var bob = await duel.UpdateAsync(Bob);

        Assert.Equal(
            [
                new MatchEvent(MatchEventKind.PlayerDone, 0, null, null, 0),
                new MatchEvent(MatchEventKind.TrickBeaten, null, null, null, 2),
                new MatchEvent(MatchEventKind.CardsDrawn, 0, null, null, 1),
                new MatchEvent(MatchEventKind.CardsDrawn, 1, null, null, 1),
                new MatchEvent(MatchEventKind.TurnChanged, 1, null, null, 0),
            ],
            bob.Events);
        Assert.DoesNotContain(Card("7♥"), bob.View.Hand);
        Assert.Contains(Card("8♥"), bob.View.Hand);
        Assert.Equal(2, bob.View.DiscardCount);
    }

    [Fact]
    public async Task Bot_AnswersAnAttackByItself()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Bob);
        await duel.SnapshotAsync(Alice);

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));

        await duel.ReplyAsync(Alice);
        var attack = await duel.UpdateAsync(Alice);
        Assert.Equal(1, attack.StateVersion);
        Assert.Empty(attack.Clocks);
        duel.Time.Advance(TakeBackTime);
        var answer = await duel.UpdateAsync(Alice);
        Assert.Equal(2, answer.StateVersion);
        Assert.Equal([new MatchEvent(MatchEventKind.CardDefended, 1, Card("Q♣"), Card("9♣"), 0)], answer.Events);
        Assert.Equal([new SeatClock(0, 30_000, 30_000)], answer.Clocks);
    }

    [Fact]
    public async Task Bot_OpensTheMatchWhenItAttacksFirst()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Alice);
        await duel.SnapshotAsync(Bob);

        duel.Time.Advance(BotThinkTime);
        var opening = await duel.UpdateAsync(Bob);

        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], opening.Events);
    }

    [Theory]
    [InlineData(false, 1000)]
    [InlineData(true, 2000)]
    public async Task Bot_ThinksForARandomTimeWithinTheBounds(bool longest, int milliseconds)
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦", new EdgeRandomSource(longest), Alice);
        await duel.SnapshotAsync(Bob);

        duel.Time.Advance(TimeSpan.FromMilliseconds(milliseconds - 1));
        duel.Rejoin(Bob);
        Assert.Equal(0, (await duel.SnapshotAsync(Bob)).StateVersion);
        duel.Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    [Fact]
    public async Task ThrowIn_MakesTheBotThinkAnew()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Bob);
        await duel.SnapshotAsync(Alice);
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.ReplyAsync(Alice);
        await duel.UpdateAsync(Alice);

        duel.Time.Advance(TakeBackTime - TimeSpan.FromMilliseconds(1));
        duel.Send(Alice, MessageType.Attack, new Attack(1, Card("9♠")));
        await duel.ReplyAsync(Alice);
        Assert.Equal(2, (await duel.UpdateAsync(Alice)).StateVersion);

        duel.Time.Advance(TakeBackTime - TimeSpan.FromMilliseconds(1));
        duel.Rejoin(Alice);
        Assert.Equal(2, (await duel.SnapshotAsync(Alice)).StateVersion);
        duel.Time.Advance(TimeSpan.FromMilliseconds(1));

        var answer = await duel.UpdateAsync(Alice);
        Assert.Equal(3, answer.StateVersion);
        Assert.Equal(MatchEventKind.CardDefended, Assert.Single(answer.Events).Kind);
    }

    [Fact]
    public async Task MatchFound_NamesTheTableAndWhoSitsWhere()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Bob);

        var match = await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);

        Assert.Equal((MatchId, Table.Id), (match.MatchId, match.TableId));
        Assert.Equal([new MatchSeat(IsBot: false, TestProfiles.Alices), new MatchSeat(IsBot: true)], match.Seats);
    }

    [Fact]
    public async Task ReturningPlayer_GetsTheMatchAsItIsNow()
    {
        var duel = await DealAndSkipSnapshots();
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.ReplyAsync(Alice);
        await duel.UpdateAsync(Alice);

        duel.Rejoin(Alice);

        var snapshot = await duel.SnapshotAsync(Alice);
        Assert.Equal(1, snapshot.StateVersion);
        Assert.Equal([new Contracts.TableSlot(Card("9♣"), null)], snapshot.View.Table);
        await duel.UpdateAsync(Bob);
        Assert.True(duel.HasNoMessages(Bob));
    }

    [Fact]
    public async Task Clocks_NameTheSeatTheMatchWaitsFor()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦");
        var bob = await duel.SnapshotAsync(Bob);

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        var defense = await duel.UpdateAsync(Bob);
        duel.Send(Bob, MessageType.Defend, new Defend(1, Card("9♣"), Card("Q♣")));
        await duel.ReplyAsync(Bob);
        var beaten = await duel.UpdateAsync(Bob);

        Assert.Equal([new SeatClock(0, 30_000, 30_000)], bob.Clocks);
        Assert.Equal([new SeatClock(1, 30_000, 30_000)], defense.Clocks);
        Assert.Equal([new SeatClock(0, 30_000, 30_000)], beaten.Clocks);
    }

    [Fact]
    public async Task ReturningPlayer_GetsTheTimeThatIsLeft()
    {
        var duel = await DealAndSkipSnapshots();
        duel.Time.Advance(TimeSpan.FromSeconds(12));

        duel.Rejoin(Alice);

        Assert.Equal([new SeatClock(0, 18_000, 30_000)], (await duel.SnapshotAsync(Alice)).Clocks);
    }

    [Fact]
    public async Task IdleAttacker_PlaysTheCheapestCardWhenTheTurnEnds()
    {
        var duel = await DealAndSkipSnapshots();

        duel.Time.Advance(TurnTime - TimeSpan.FromMilliseconds(1));
        duel.Rejoin(Alice);
        Assert.Equal(0, (await duel.SnapshotAsync(Alice)).StateVersion);
        duel.Time.Advance(TimeSpan.FromMilliseconds(1));

        var update = await duel.UpdateAsync(Alice);
        Assert.Equal(1, update.StateVersion);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], update.Events);
    }

    [Fact]
    public async Task IdleDefender_TakesAndAnIdleAttackerIsDone()
    {
        var duel = await DealAndSkipSnapshots();
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.UpdateAsync(Bob);

        duel.Time.Advance(TurnTime);
        var take = await duel.UpdateAsync(Bob);
        duel.Time.Advance(TurnTime);
        var done = await duel.UpdateAsync(Bob);

        Assert.Equal([new MatchEvent(MatchEventKind.TakeDeclared, 1, null, null, 0)], take.Events);
        Assert.Equal(new MatchEvent(MatchEventKind.PlayerDone, 0, null, null, 0), done.Events[0]);
        Assert.Contains(new MatchEvent(MatchEventKind.CardsTaken, 1, null, null, 1), done.Events);
    }

    [Fact]
    public async Task AcceptedCommand_StartsTheTurnTimeAnew()
    {
        var duel = await DealAndSkipSnapshots();
        duel.Time.Advance(TimeSpan.FromSeconds(20));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.UpdateAsync(Bob);

        duel.Time.Advance(TimeSpan.FromSeconds(20));
        duel.Rejoin(Bob);

        var snapshot = await duel.SnapshotAsync(Bob);
        Assert.Equal(1, snapshot.StateVersion);
        Assert.Equal([new SeatClock(1, 10_000, 30_000)], snapshot.Clocks);
    }

    [Fact]
    public async Task TurnThatEndsWhileACommandIsApplied_CostsTheNextPlayerNothing()
    {
        var time = new FakeTimeProvider();
        var inboxes = new Inboxes();
        inboxes.Sending += (_, envelope) =>
        {
            if (envelope.Type == MessageType.CommandReply)
            {
                time.Advance(TurnTime);
            }
        };
        var host = new MatchHost(MatchId, Table, DurakGame.Create([Alice, Bob], new StubRandomSource(0)), Seed, [TestProfiles.Seat(Alice, _phone), TestProfiles.Seat(Bob, _phone)], inboxes, new MemoryMatchLog(), time, Options, BotPace);
        _ = host.RunAsync();
        host.TakeSeat(new Participant(Alice, _phone));
        host.TakeSeat(new Participant(Bob, _phone));
        await inboxes.NextAsync(Alice);
        var start = ProtocolSerializer.Deserialize<MatchSnapshot>((await inboxes.NextAsync(Alice)).Payload);
        var card = start.AvailableActions[0].Card!;

        host.TryPost(Alice, MatchCommand.Read(new Envelope(MessageType.Attack, 1, ProtocolSerializer.Serialize(new Attack(0, card)))));

        Assert.Equal(MessageType.CommandReply, (await inboxes.NextAsync(Alice)).Type);
        Assert.Equal(MessageType.MatchUpdate, (await inboxes.NextAsync(Alice)).Type);
        host.TryRejoin(new Participant(Alice, _phone));

        Assert.Equal(MessageType.MatchFound, (await inboxes.NextAsync(Alice)).Type);
        Assert.Equal(1, ProtocolSerializer.Deserialize<MatchSnapshot>((await inboxes.NextAsync(Alice)).Payload).StateVersion);
    }

    [Fact]
    public async Task AbandonedMatch_PlaysItselfToTheEnd()
    {
        var duel = Shuffle(seed: 1, bots: Bob);
        var last = (await duel.SnapshotAsync(Alice)).View;

        while (last.Phase != MatchPhase.Finished)
        {
            if (duel.HasNoMessages(Alice))
            {
                duel.Time.Advance(TurnTime);
            }

            last = (await duel.UpdateAsync(Alice)).View;
        }

        await duel.Completion;
    }

    [Fact]
    public async Task FinishedMatch_NamesTheLoserAndTakesNoMoreCommands()
    {
        var duel = Deal("6♦ 6♣ 6♥ 6♠ 7♣ 7♥", "7♦ 8♦ 9♦ 10♦ J♦ Q♦");
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        var version = 0;

        foreach (var (attack, defense) in new[] { ("6♣", "7♦"), ("6♥", "8♦"), ("6♠", "9♦"), ("7♣", "10♦"), ("7♥", "J♦") })
        {
            duel.Send(Alice, MessageType.Attack, new Attack(version++, Card(attack)));
            duel.Send(Bob, MessageType.Defend, new Defend(version++, Card(attack), Card(defense)));
        }

        duel.Send(Bob, MessageType.Attack, new Attack(version++, Card("Q♦")));
        duel.Send(Alice, MessageType.Take, new Take(version++));
        await duel.Completion;

        var last = await UpdateAtAsync(duel, Alice, version);
        Assert.Equal(MatchPhase.Finished, last.View.Phase);
        Assert.Equal(0, last.View.Loser);
        Assert.Equal(new MatchEvent(MatchEventKind.GameEnded, 0, null, null, 0), last.Events[^1]);
        Assert.Empty(last.AvailableActions);
        Assert.False(duel.Send(Bob, MessageType.Done, new Done(version)));
    }

    [Fact]
    public async Task FailedMatch_TakesNoMoreCommands()
    {
        var game = DurakGame.Create([Alice, Bob], new StubRandomSource(0));
        var host = new MatchHost(MatchId, Table, game, Seed, [TestProfiles.Seat(Alice, _phone), TestProfiles.Seat(Bob, _phone)], new BrokenMessenger(), new MemoryMatchLog(), new FakeTimeProvider(), Options, BotPace);

        await Assert.ThrowsAsync<IOException>(host.RunAsync);

        Assert.False(host.TryPost(Alice, new MatchCommand(1, 0, new GameCommand.Done())));
    }

    private static async Task<MatchUpdate> UpdateAtAsync(HostedDuel duel, PlayerId player, int version)
    {
        while (true)
        {
            var envelope = await duel.NextAsync(player);
            if (envelope.Type == MessageType.MatchUpdate
                && ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload) is var update
                && update.StateVersion == version)
            {
                return update;
            }
        }
    }

    private static async Task<HostedDuel> DealAndSkipSnapshots()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦");
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        return duel;
    }

    private sealed class EdgeRandomSource(bool highest) : IRandomSource
    {
        public int NextBelow(int exclusiveMax)
        {
            return highest ? exclusiveMax - 1 : 0;
        }
    }

    private sealed class BrokenMessenger : IPlayerMessenger
    {
        public void Send(PlayerId player, Envelope envelope)
        {
            throw new IOException();
        }

        public void Disconnect(PlayerId player)
        {
        }
    }
}
