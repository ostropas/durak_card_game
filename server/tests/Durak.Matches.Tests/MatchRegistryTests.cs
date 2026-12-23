using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchRegistryTests
{
    private const int Seed = 1;

    private readonly Inboxes _inboxes = new();
    private readonly MatchRegistry _matches;

    public MatchRegistryTests()
    {
        _matches = new MatchRegistry(_inboxes, NullLogger<MatchRegistry>.Instance);
    }

    [Fact]
    public async Task QuickMatch_IsPlayedToTheEndAndFollowedByANewOne()
    {
        _matches.JoinQuickMatch(Alice);
        var (first, end) = await Client(Alice).PlayAsync();
        _matches.JoinQuickMatch(Alice);
        var (second, _) = await Client(Alice).PlayAsync();

        Assert.Equal(MatchPhase.Finished, end.Phase);
        Assert.Equal([new MatchSeat(IsBot: false), new MatchSeat(IsBot: true)], first.Seats);
        Assert.NotEqual(first.MatchId, second.MatchId);
    }

    [Fact]
    public async Task JoiningDuringTheLastUpdate_StartsANewMatchAfterIt()
    {
        var joined = false;
        _inboxes.Sending += (player, envelope) =>
        {
            if (!joined && envelope.Type == MessageType.MatchUpdate
                && ProtocolSerializer.Deserialize<MatchUpdate>(envelope.Payload).View.Phase == MatchPhase.Finished)
            {
                joined = true;
                _matches.JoinQuickMatch(player);
            }
        };

        _matches.JoinQuickMatch(Alice);
        var (first, _) = await Client(Alice).PlayAsync();
        var (second, _) = await Client(Alice).PlayAsync();

        Assert.NotEqual(first.MatchId, second.MatchId);
    }

    [Fact]
    public async Task JoiningAgainDuringAMatch_ReturnsToIt()
    {
        _matches.JoinQuickMatch(Alice);
        var (first, dealt) = await ReceiveMatchAsync(Alice);

        _matches.JoinQuickMatch(Alice);
        var (again, now) = await ReceiveMatchAsync(Alice);

        Assert.Equal(first.MatchId, again.MatchId);
        Assert.Equal(dealt.View.Trump, now.View.Trump);
    }

    [Fact]
    public async Task FinishedMatch_IsNoLongerThePlayersMatch()
    {
        _matches.JoinQuickMatch(Alice);
        var running = _matches.FindMatch(Alice);

        var (match, _) = await Client(Alice).PlayAsync();

        Assert.Equal(match.MatchId, running);
        Assert.Null(_matches.FindMatch(Alice));
    }

    [Fact]
    public async Task EveryPlayer_HasAMatchOfTheirOwn()
    {
        _matches.JoinQuickMatch(Alice);
        _matches.JoinQuickMatch(Bob);

        var matches = await Task.WhenAll(Client(Alice).PlayAsync(), Client(Bob).PlayAsync());

        Assert.NotEqual(matches[0].Match.MatchId, matches[1].Match.MatchId);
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
        _matches.JoinQuickMatch(Alice);

        _matches.JoinQuickMatch(Alice);

        var (_, end) = await Client(Alice).PlayAsync();
        Assert.Equal(MatchPhase.Finished, end.Phase);
    }

    private async Task<(MatchFound Match, MatchSnapshot Snapshot)> ReceiveMatchAsync(PlayerId player)
    {
        var match = ProtocolSerializer.Deserialize<MatchFound>((await NextAsync(player, MessageType.MatchFound)).Payload);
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

    private RandomClient Client(PlayerId player)
    {
        return new RandomClient(() => _inboxes.NextAsync(player), envelope => _matches.Execute(player, MatchCommand.Read(envelope)), Seed);
    }
}
