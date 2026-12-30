using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchRegistryTests : IDisposable
{
    private const int Seed = 1;

    private readonly Inboxes _inboxes = new();
    private readonly StubMatchLogs _logs = new();
    private readonly StubMatchResults _results = new();
    private readonly FakeTimeProvider _time = new();
    private readonly MatchRegistry _matches;

    public MatchRegistryTests()
    {
        var options = new MatchOptions { MinBotThinkTime = TimeSpan.Zero, MaxBotThinkTime = TimeSpan.Zero, TakeBackTime = TimeSpan.Zero };
        _matches = new MatchRegistry(_inboxes, _logs, _results, _time, options, NullLogger<MatchRegistry>.Instance);
    }

    public void Dispose()
    {
        _matches.Dispose();
    }

    [Fact]
    public async Task Match_IsPlayedToTheEndAndFollowedByANewOne()
    {
        _matches.Start(Table, Seat(Alice));
        var (first, end) = await Client(Alice).PlayAsync();
        _matches.Start(Table, Seat(Alice));
        var (second, _) = await Client(Alice).PlayAsync();

        Assert.Equal(MatchPhase.Finished, end.Phase);
        Assert.Equal([new MatchSeat(IsBot: false, TestProfiles.Alices), new MatchSeat(IsBot: true)], first.Seats);
        Assert.NotEqual(first.MatchId, second.MatchId);
    }

    [Fact]
    public async Task StartingDuringTheLastUpdate_StartsANewMatchAfterIt()
    {
        bool? rejoined = null;
        _inboxes.Sending += (player, envelope) =>
        {
            if (rejoined is null && envelope.Type == MessageType.MatchUpdate
                && ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload).View.Phase == MatchPhase.Finished)
            {
                rejoined = _matches.TryRejoin(new Participant(player, _inboxes));
                _matches.Start(Table, Seat(player));
            }
        };

        _matches.Start(Table, Seat(Alice));
        var (first, _) = await Client(Alice).PlayAsync();
        var (second, _) = await Client(Alice).PlayAsync();

        Assert.False(rejoined);
        Assert.NotEqual(first.MatchId, second.MatchId);
    }

    [Fact]
    public async Task RejoiningDuringAMatch_ReturnsToIt()
    {
        _matches.Start(Table, Seat(Alice));
        var (first, dealt) = await ReceiveMatchAsync(Alice);

        Assert.True(_matches.TryRejoin(new Participant(Alice, _inboxes)));
        var (again, now) = await ReceiveMatchAsync(Alice);

        Assert.Equal(first.MatchId, again.MatchId);
        Assert.Equal(dealt.View.Trump, now.View.Trump);
    }

    [Fact]
    public async Task FinishedMatch_IsNoLongerThePlayersMatch()
    {
        _matches.Start(Table, Seat(Alice));
        var running = _matches.FindMatch(Alice);

        var (match, _) = await Client(Alice).PlayAsync();

        Assert.Equal(match.MatchId, running);
        Assert.Null(_matches.FindMatch(Alice));
    }

    [Fact]
    public async Task EveryPlayer_HasAMatchOfTheirOwn()
    {
        _matches.Start(Table, Seat(Alice));
        _matches.Start(Table, Seat(Bob));

        var matches = await Task.WhenAll(Client(Alice).PlayAsync(), Client(Bob).PlayAsync());

        Assert.NotEqual(matches[0].Match.MatchId, matches[1].Match.MatchId);
    }

    [Fact]
    public async Task TwoPlayers_ShareOneMatchAndPlayAnother()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var first = await Task.WhenAll(Client(Alice).PlayAsync(), Client(Bob).PlayAsync());
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var second = await Task.WhenAll(Client(Alice).PlayAsync(), Client(Bob).PlayAsync());

        Assert.Equal([new MatchSeat(IsBot: false, TestProfiles.Alices), new MatchSeat(IsBot: false, TestProfiles.Bobs)], first[0].Match.Seats);
        Assert.Equal(first[0].Match.MatchId, first[1].Match.MatchId);
        Assert.Equal(second[0].Match.MatchId, second[1].Match.MatchId);
        Assert.NotEqual(first[0].Match.MatchId, second[0].Match.MatchId);
        Assert.Null(_matches.FindMatch(Alice));
        Assert.Null(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task SeatTakenInAnotherMatch_DoesNotDealThisOne()
    {
        _matches.Start(Table, Seat(Alice));
        var match = ProtocolSerializer.Deserialize<MatchFound>((await NextAsync(Alice, MessageType.MatchFound)).Payload);

        _matches.TakeSeat(new Participant(Alice, _inboxes), Guid.NewGuid());
        _matches.Execute(Alice, new MatchCommand(1, 0, new GameCommand.Take()));
        var answer = await _inboxes.NextAsync(Alice);
        _matches.TakeSeat(new Participant(Alice, _inboxes), match.MatchId);
        var dealt = await _inboxes.NextAsync(Alice);

        Assert.Equal(MessageType.CommandReply, answer.Type);
        Assert.Equal(MessageType.MatchSnapshot, dealt.Type);
    }

    [Fact]
    public async Task ConcededMatch_IsNoLongerThePlayersMatch()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var match = ProtocolSerializer.Deserialize<MatchFound>((await NextAsync(Alice, MessageType.MatchFound)).Payload);

        _matches.Concede(Alice, Guid.NewGuid());
        _matches.Execute(Alice, new MatchCommand(1, 0, new GameCommand.Take()));
        var afterAnotherMatchWasConceded = await _inboxes.NextAsync(Alice);
        _matches.Concede(Alice, match.MatchId);
        var end = ProtocolSerializer.Deserialize<MatchUpdate>((await NextAsync(Bob, MessageType.MatchUpdate)).Payload);

        Assert.Equal(MessageType.CommandReply, afterAnotherMatchWasConceded.Type);
        Assert.Equal(end.View.Seat, 1 - end.View.Loser);
        Assert.Null(_matches.FindMatch(Alice));
        Assert.Null(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task Match_IsLoggedWithTheSeedItWasDealtFrom()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var (match, dealt) = await ReceiveMatchAsync(Alice, Bob);

        var header = _logs.Of(match.MatchId).Header;
        Assert.Equal([Alice, Bob], header.Seats);
        var again = DurakGame.Create([Alice, Bob], new SeededRandomSource(header.Seed)).GetViewFor(Alice);
        Assert.Equal(dealt.View.Hand.Select(card => ((int)card.Rank, (int)card.Suit)), again.Hand.Select(card => ((int)card.Rank, (int)card.Suit)));
    }

    [Fact]
    public async Task EndedMatch_IsRecorded()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var (match, _) = await ReceiveMatchAsync(Alice, Bob);

        _matches.Concede(Alice, match.MatchId);

        var result = await _results.NextAsync();
        Assert.Equal(match.MatchId, result.MatchId);
        Assert.Equal([new SeatResult(Alice, SeatOutcome.Lost), new SeatResult(Bob, SeatOutcome.Won)], result.Seats);
    }

    [Fact]
    public async Task MatchThatCannotBeLogged_SendsItsPlayersAwayWithoutAResult()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var (match, _) = await ReceiveMatchAsync(Alice, Bob);
        _logs.Of(match.MatchId).BeforeWrite = _ => throw new IOException();

        _matches.Concede(Alice, match.MatchId);

        Assert.Equal([Alice, Bob], [await _inboxes.NextDisconnectedAsync(), await _inboxes.NextDisconnectedAsync()]);
        Assert.Null(_matches.FindMatch(Alice));
        Assert.Null(_matches.FindMatch(Bob));
        Assert.True(_results.IsEmpty);
    }

    [Fact]
    public async Task PlayerAlreadyInANewMatch_IsNotSentAwayWithTheFailedOne()
    {
        _matches.Start(Table, Seat(Alice), Seat(Bob));
        var (failing, _) = await ReceiveMatchAsync(Alice, Bob);
        var write = new TaskCompletionSource();
        _logs.Of(failing.MatchId).BeforeWrite = _ => write.Task;
        _matches.Concede(Bob, failing.MatchId);

        _matches.Start(Table, Seat(Alice));
        write.SetException(new IOException());

        Assert.Equal(Bob, await _inboxes.NextDisconnectedAsync());
        var (next, _) = await ReceiveMatchAsync(Alice);
        Assert.Equal(next.MatchId, _matches.FindMatch(Alice));
    }

    [Fact]
    public async Task CommandWithoutAMatch_IsAnswered()
    {
        _matches.Execute(Alice, new MatchCommand(42, 0, new GameCommand.Take()));

        var reply = await _inboxes.NextAsync(Alice);
        Assert.Equal(42u, reply.RequestId);
        Assert.Equal(
            new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.GameFinished),
            ProtocolSerializer.Deserialize<CommandReply>(reply.Payload));
    }

    [Fact]
    public async Task FailedMatch_DoesNotKeepThePlayerFromANewOne()
    {
        _inboxes.FailNextSend();
        _matches.Start(Table, Seat(Alice));

        Assert.False(_matches.TryRejoin(new Participant(Alice, _inboxes)));
        _matches.Start(Table, Seat(Alice));

        var (_, end) = await Client(Alice).PlayAsync();
        Assert.Equal(MatchPhase.Finished, end.Phase);
    }

    private async Task<(MatchFound Match, MatchSnapshot Snapshot)> ReceiveMatchAsync(PlayerId player, params PlayerId[] opponents)
    {
        var match = ProtocolSerializer.Deserialize<MatchFound>((await NextAsync(player, MessageType.MatchFound)).Payload);
        foreach (var seated in opponents.Append(player))
        {
            _matches.TakeSeat(new Participant(seated, _inboxes), match.MatchId);
        }

        var snapshot = ProtocolSerializer.Deserialize<MatchSnapshot>((await NextAsync(player, MessageType.MatchSnapshot)).Payload);
        return (match, snapshot);
    }

    private async Task<Envelope> NextAsync(PlayerId player, MessageType type)
    {
        while (true)
        {
            var envelope = await _inboxes.NextAsync(player);
            if (envelope.Type == type)
            {
                return envelope;
            }
        }
    }

    private SeatedPlayer Seat(PlayerId player)
    {
        return TestProfiles.Seat(player, _inboxes);
    }

    private RandomClient Client(PlayerId player)
    {
        return new RandomClient(() => _inboxes.NextAsync(player), envelope => Send(player, envelope), Seed);
    }

    private void Send(PlayerId player, Envelope envelope)
    {
        if (envelope.Type == MessageType.TableReady)
        {
            _matches.TakeSeat(new Participant(player, _inboxes), ProtocolSerializer.Deserialize<TableReady>(envelope.Payload).MatchId);
            return;
        }

        _matches.Execute(player, MatchCommand.Read(envelope));
    }
}
