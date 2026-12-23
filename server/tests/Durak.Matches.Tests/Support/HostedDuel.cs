using Durak.Contracts;
using Durak.Domain;
using Durak.Domain.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Durak.Matches.Tests.Support;

internal sealed class HostedDuel
{
    public static readonly PlayerId Alice = new(new Guid(1, 0, 0, new byte[8]));
    public static readonly PlayerId Bob = new(new Guid(2, 0, 0, new byte[8]));

    public static readonly Guid MatchId = new(9, 0, 0, new byte[8]);

    public static readonly TimeSpan TurnTime = TimeSpan.FromSeconds(30);

    private readonly Inboxes _inboxes = new();
    private readonly MatchHost _host;

    private HostedDuel(DurakGame game, PlayerId[] bots)
    {
        _host = new MatchHost(MatchId, game, bots, _inboxes, Time, TurnTime);
        Completion = _host.RunAsync().WaitAsync(Inboxes.HangGuard);
    }

    public FakeTimeProvider Time { get; } = new();

    public Task Completion { get; }

    public static HostedDuel Deal(string alice, string bob, string stock = "", params PlayerId[] bots)
    {
        var deck = Cards.Hand(alice).Zip(Cards.Hand(bob), (first, second) => new[] { first, second })
            .SelectMany(pair => pair)
            .Concat(Cards.Hand(stock))
            .ToList();

        return new HostedDuel(DurakGame.Create([Alice, Bob], deck, new StubRandomSource(0)), bots);
    }

    public static HostedDuel Shuffle(int seed, params PlayerId[] bots)
    {
        return new HostedDuel(DurakGame.Create([Alice, Bob], new TestRandomSource(seed)), bots);
    }

    public static Contracts.Card Card(string text)
    {
        var card = Cards.Card(text);
        return new Contracts.Card(Enum.Parse<Contracts.Rank>(card.Rank.ToString()), Enum.Parse<Contracts.Suit>(card.Suit.ToString()));
    }

    public static Contracts.Card[] Hand(string text)
    {
        return [.. text.Split(' ').Select(Card)];
    }

    public bool Send(PlayerId player, Envelope envelope)
    {
        return _host.TryPost(player, MatchCommand.Read(envelope));
    }

    public bool Rejoin(PlayerId player)
    {
        return _host.TryRejoin(player);
    }

    public bool Send<T>(PlayerId player, MessageType type, T message, uint requestId = 1)
    {
        return Send(player, new Envelope(type, requestId, ProtocolSerializer.Serialize(message)));
    }

    public Task<Envelope> NextAsync(PlayerId player)
    {
        return _inboxes.NextAsync(player);
    }

    public async Task<T> ReceiveAsync<T>(PlayerId player, MessageType type)
    {
        var envelope = await _inboxes.NextAsync(player);
        Assert.Equal(type, envelope.Type);
        return ProtocolSerializer.Deserialize<T>(envelope.Payload);
    }

    public async Task<MatchSnapshot> SnapshotAsync(PlayerId player)
    {
        await ReceiveAsync<MatchFound>(player, MessageType.MatchFound);
        return await ReceiveAsync<MatchSnapshot>(player, MessageType.MatchSnapshot);
    }

    public Task<MatchUpdate> UpdateAsync(PlayerId player)
    {
        return ReceiveAsync<MatchUpdate>(player, MessageType.MatchUpdate);
    }

    public Task<CommandReply> ReplyAsync(PlayerId player)
    {
        return ReceiveAsync<CommandReply>(player, MessageType.CommandReply);
    }

    public bool HasNoMessages(PlayerId player)
    {
        return _inboxes.IsEmpty(player);
    }
}
