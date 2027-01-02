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

    // Shorter than a turn, so that a test can tell which of the two has run out.
    public static readonly TimeSpan ReturnTime = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan LogTimeout = TimeSpan.FromSeconds(4);

    public static readonly TimeSpan BotThinkTime = TimeSpan.FromSeconds(1.25);

    public static readonly TimeSpan TakeBackTime = TimeSpan.FromSeconds(3);

    public static readonly TimeSpan SeatingTime = TimeSpan.FromSeconds(8);

    public static readonly MatchTable Table = new(7, TurnTime);

    public static readonly MatchOptions Options = new()
    {
        ReturnTime = ReturnTime,
        MinBotThinkTime = TimeSpan.FromSeconds(1),
        MaxBotThinkTime = TimeSpan.FromSeconds(2),
        TakeBackTime = TakeBackTime,
        SeatingTime = SeatingTime,
        LogTimeout = LogTimeout,
    };

    public static readonly byte[] Seed = [4, 5, 6];

    public static readonly IRandomSource BotPace = new StubRandomSource((int)(BotThinkTime - Options.MinBotThinkTime).TotalMilliseconds);

    private readonly Inboxes _inboxes = new();
    private readonly Dictionary<PlayerId, object> _connections;
    private readonly MatchHost _host;

    private HostedDuel(DurakGame game, PlayerId[] bots, IRandomSource? botPace = null, bool seated = true)
    {
        _connections = game.Seats.Except(bots).ToDictionary(player => player, _ => new object());
        _host = new MatchHost(MatchId, Table, game, Seed, [.. _connections.Select(seat => TestProfiles.Seat(seat.Key, seat.Value))], _inboxes, Log, Time, Options, botPace ?? BotPace);
        Completion = PlayAsync();
        if (seated)
        {
            foreach (var player in _connections.Keys)
            {
                TakeSeat(player);
            }
        }
    }

    public event Action<PlayerId, Envelope> Sending
    {
        add => _inboxes.Sending += value;
        remove => _inboxes.Sending -= value;
    }

    public FakeTimeProvider Time { get; } = new();

    public MemoryMatchLog Log { get; } = new();

    public Task<MatchResult> Completion { get; }

    public static HostedDuel Deal(string alice, string bob, string stock = "", IRandomSource? botPace = null, params PlayerId[] bots)
    {
        return new HostedDuel(DurakGame.Create([Alice, Bob], Deck(alice, bob, stock), new StubRandomSource(0)), bots, botPace);
    }

    public static HostedDuel DealBeforeThePlayersSit(string alice, string bob, string stock, params PlayerId[] bots)
    {
        return new HostedDuel(DurakGame.Create([Alice, Bob], Deck(alice, bob, stock), new StubRandomSource(0)), bots, seated: false);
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
        if (envelope.Type == MessageType.TableReady)
        {
            TakeSeat(player);
            return true;
        }

        return _host.TryPost(player, MatchCommand.Read(envelope));
    }

    public bool Rejoin(PlayerId player)
    {
        _connections[player] = new object();
        return _host.TryRejoin(CurrentParticipant(player));
    }

    public Participant CurrentParticipant(PlayerId player)
    {
        return new Participant(player, _connections[player]);
    }

    public void Disconnect(Participant participant)
    {
        _host.Disconnect(participant);
    }

    public void LoseConnection(PlayerId player)
    {
        Disconnect(CurrentParticipant(player));
    }

    public void Leave(PlayerId player)
    {
        _host.Leave(CurrentParticipant(player));
    }

    public void Concede(PlayerId player)
    {
        _host.Concede(player);
    }

    public void TakeSeat(PlayerId player)
    {
        _host.TakeSeat(CurrentParticipant(player));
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

    public Task<SeatStatusChanged> StatusAsync(PlayerId player)
    {
        return ReceiveAsync<SeatStatusChanged>(player, MessageType.SeatStatusChanged);
    }

    public Task<CommandReply> ReplyAsync(PlayerId player)
    {
        return ReceiveAsync<CommandReply>(player, MessageType.CommandReply);
    }

    public bool HasNoMessages(PlayerId player)
    {
        return _inboxes.IsEmpty(player);
    }

    private async Task<MatchResult> PlayAsync()
    {
        var result = await _host.RunAsync().WaitAsync(Inboxes.HangGuard);
        Assert.NotNull(result);
        return result;
    }

    private static List<Domain.Card> Deck(string alice, string bob, string stock)
    {
        return Cards.Hand(alice).Zip(Cards.Hand(bob), (first, second) => new[] { first, second })
            .SelectMany(pair => pair)
            .Concat(Cards.Hand(stock))
            .ToList();
    }
}
