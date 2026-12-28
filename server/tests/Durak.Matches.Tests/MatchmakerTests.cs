using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchmakerTests : IDisposable
{
    private static readonly TimeSpan BotDelay = TimeSpan.FromSeconds(10);

    private readonly object _alicesPhone = new();
    private readonly object _bobsPhone = new();
    private readonly Inboxes _inboxes = new();
    private readonly FakeTimeProvider _time = new();
    private readonly MatchRegistry _matches;
    private readonly Matchmaker _matchmaker;

    public MatchmakerTests()
    {
        var options = new MatchOptions { BotDelay = BotDelay };
        _matches = new MatchRegistry(_inboxes, new MemoryMatchLog(), new StubMatchResults(), _time, options, NullLogger<MatchRegistry>.Instance);
        _matchmaker = new Matchmaker(_matches, _time, options);
    }

    public void Dispose()
    {
        _matches.Dispose();
    }

    [Fact]
    public async Task TwoPlayers_AreSeatedTogetherAtOnce()
    {
        _matchmaker.Join(Alice, _alicesPhone);
        _matchmaker.Join(Bob, _bobsPhone);

        var alice = await MatchAsync(Alice);
        var bob = await MatchAsync(Bob);
        Assert.Equal(alice.MatchId, bob.MatchId);
        Assert.DoesNotContain(new MatchSeat(IsBot: true), alice.Seats);
    }

    [Fact]
    public async Task LonePlayer_GetsABotAfterTheDelay()
    {
        _matchmaker.Join(Alice, _alicesPhone);

        _time.Advance(BotDelay - TimeSpan.FromMilliseconds(1));
        Assert.Null(_matches.FindMatch(Alice));
        _time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Contains(new MatchSeat(IsBot: true), (await MatchAsync(Alice)).Seats);
    }

    [Fact]
    public void PlayerWhoLeft_IsNeitherSeatedNorGivenABot()
    {
        _matchmaker.Join(Alice, _alicesPhone);
        _matchmaker.Leave(_alicesPhone);

        _matchmaker.Join(Bob, _bobsPhone);
        _time.Advance(BotDelay);

        Assert.Null(_matches.FindMatch(Alice));
        Assert.NotNull(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task PlayerWhoAsksTwice_WaitsAnewAndNeverPlaysThemselves()
    {
        _matchmaker.Join(Alice, _alicesPhone);
        _time.Advance(BotDelay / 2);
        _matchmaker.Join(Alice, _alicesPhone);
        _time.Advance(BotDelay / 2);
        Assert.Null(_matches.FindMatch(Alice));

        _matchmaker.Join(Bob, _bobsPhone);

        Assert.Equal((await MatchAsync(Alice)).MatchId, (await MatchAsync(Bob)).MatchId);
    }

    [Fact]
    public void OldConnectionClosingLate_DoesNotStopTheSearchOfTheNewOne()
    {
        _matchmaker.Join(Alice, _alicesPhone);
        _matchmaker.Join(Alice, new object());

        _matchmaker.Leave(_alicesPhone);
        _time.Advance(BotDelay);

        Assert.NotNull(_matches.FindMatch(Alice));
    }

    [Fact]
    public async Task PlayerInAMatch_ReturnsToItAndTakesNoOpponent()
    {
        _matchmaker.Join(Alice, _alicesPhone);
        _time.Advance(BotDelay);
        var match = await MatchAsync(Alice);

        _matchmaker.Join(Alice, _alicesPhone);
        _matchmaker.Join(Bob, _bobsPhone);

        Assert.Equal(match.MatchId, (await MatchAsync(Alice)).MatchId);
        Assert.Null(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task ThirdPlayer_WaitsForAnotherMatch()
    {
        var carol = new PlayerId(new Guid(3, 0, 0, new byte[8]));
        _matchmaker.Join(Alice, _alicesPhone);
        _matchmaker.Join(Bob, _bobsPhone);
        _matchmaker.Join(carol, new object());

        var first = await MatchAsync(Alice);
        _time.Advance(BotDelay);

        Assert.Equal(first.MatchId, _matches.FindMatch(Alice));
        Assert.NotEqual(first.MatchId, (await MatchAsync(carol)).MatchId);
    }

    private async Task<MatchFound> MatchAsync(PlayerId player)
    {
        while (true)
        {
            var envelope = await _inboxes.NextAsync(player);
            if (envelope.Type == MessageType.MatchFound)
            {
                return ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
            }
        }
    }
}
