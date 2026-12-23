using System.Collections.Immutable;
using System.Threading.Channels;
using Durak.Bots;
using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches;

public sealed class MatchHost
{
    private const uint NoRequest = 0;

    private readonly Channel<Post> _mailbox = Channel.CreateUnbounded<Post>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DurakGame _game;
    private readonly ImmutableArray<PlayerId> _bots;
    private readonly ImmutableArray<PlayerId> _humans;
    private readonly IPlayerMessenger _messenger;
    private readonly TimeProvider _time;
    private readonly TimeSpan _turnTime;
    private volatile bool _isOver;
    private long _turnStartedAt;
    private ITimer? _turnTimer;

    public MatchHost(Guid id, DurakGame game, IReadOnlyCollection<PlayerId> bots, IPlayerMessenger messenger, TimeProvider time, TimeSpan turnTime)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(bots);
        ArgumentNullException.ThrowIfNull(messenger);
        ArgumentNullException.ThrowIfNull(time);

        Id = id;
        _game = game;
        _bots = [.. game.Seats.Where(bots.Contains)];
        _humans = [.. game.Seats.Except(_bots)];
        _messenger = messenger;
        _time = time;
        _turnTime = turnTime;
    }

    public Guid Id { get; }

    public int StateVersion { get; private set; }

    public bool IsOver => _isOver;

    public Task Ended => _ended.Task;

    public bool TryPost(PlayerId player, MatchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return _mailbox.Writer.TryWrite(new Post.Command(player, command));
    }

    public bool TryRejoin(PlayerId player)
    {
        return _mailbox.Writer.TryWrite(new Post.Rejoin(player));
    }

    public async Task RunAsync()
    {
        try
        {
            StartTurn();
            foreach (var player in _humans)
            {
                Welcome(player);
            }

            PostBotMoves();

            await foreach (var post in _mailbox.Reader.ReadAllAsync())
            {
                Handle(post);
            }
        }
        finally
        {
            Close();
            _turnTimer?.Dispose();
            _ended.SetResult();
        }
    }

    private void Close()
    {
        _isOver = true;
        _mailbox.Writer.TryComplete();
    }

    private void Handle(Post post)
    {
        switch (post)
        {
            case Post.Command(var player, var command):
                Execute(player, command);
                break;

            case Post.Rejoin(var player):
                Welcome(player);
                break;

            case Post.TurnExpired(var version):
                MoveForIdlePlayer(version);
                break;
        }
    }

    private void Welcome(PlayerId player)
    {
        MatchSeat[] seats = [.. _game.Seats.Select(seat => new MatchSeat(_bots.Contains(seat)))];

        Send(player, MessageType.MatchFound, NoRequest, new MatchFound(Id, seats));
        Send(player, MessageType.MatchSnapshot, NoRequest, new MatchSnapshot(StateVersion, View(player), Actions(player), Clocks()));
    }

    private void Execute(PlayerId player, MatchCommand command)
    {
        if (command.StateVersion != StateVersion)
        {
            Reply(player, command, new CommandReply(CommandOutcome.Stale, null));
            return;
        }

        var result = _game.Execute(player, command.Command);
        if (result.Rejection is { } rejection)
        {
            Reply(player, command, new CommandReply(CommandOutcome.Rejected, rejection.ToContract()));
            return;
        }

        Reply(player, command, new CommandReply(CommandOutcome.Accepted, null));
        Advance(result.Events);
    }

    private void MoveForIdlePlayer(int version)
    {
        if (version != StateVersion)
        {
            return;
        }

        foreach (var player in _humans)
        {
            if (IdleMoveOf(player) is { } move)
            {
                Advance(_game.Execute(player, move).Events);
                return;
            }
        }
    }

    private void Advance(IReadOnlyList<GameEvent> events)
    {
        StateVersion++;
        StartTurn();

        var ended = events.OfType<GameEvent.GameEnded>().Any();
        if (ended)
        {
            // Before the last update: a player who has seen it may ask for a new match at once.
            Close();
        }

        SendUpdates(events);

        if (!ended)
        {
            PostBotMoves();
        }
    }

    private void StartTurn()
    {
        var version = StateVersion;
        _turnTimer?.Dispose();
        _turnStartedAt = _time.GetTimestamp();
        _turnTimer = _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.TurnExpired(version)), null, _turnTime, Timeout.InfiniteTimeSpan);
    }

    private void PostBotMoves()
    {
        foreach (var bot in _bots)
        {
            var move = EasyBot.Choose(_game.GetViewFor(bot), _game.GetAvailableActions(bot));
            if (move is not null)
            {
                TryPost(bot, new MatchCommand(NoRequest, StateVersion, move));
            }
        }
    }

    private void Reply(PlayerId player, MatchCommand command, CommandReply reply)
    {
        if (!_bots.Contains(player))
        {
            Send(player, MessageType.CommandReply, command.RequestId, reply);
        }
    }

    private void SendUpdates(IReadOnlyList<GameEvent> gameEvents)
    {
        MatchEvent[] events = [.. gameEvents.Select(gameEvent => gameEvent.ToContract(_game.Seats))];

        foreach (var player in _humans)
        {
            Send(player, MessageType.MatchUpdate, NoRequest, new MatchUpdate(StateVersion, events, View(player), Actions(player), Clocks()));
        }
    }

    private MatchView View(PlayerId player)
    {
        return _game.GetViewFor(player).ToContract(player, _game.Seats);
    }

    private MatchAction[] Actions(PlayerId player)
    {
        return [.. _game.GetAvailableActions(player).Select(ContractMapping.ToContract)];
    }

    private SeatClock[] Clocks()
    {
        var left = _turnTime - _time.GetElapsedTime(_turnStartedAt);
        var remaining = (int)Math.Max(left.TotalMilliseconds, 0);
        return
        [
            .. _humans
                .Where(player => IdleMoveOf(player) is not null)
                .Select(player => new SeatClock(_game.Seats.SeatOf(player), remaining, (int)_turnTime.TotalMilliseconds)),
        ];
    }

    private GameCommand? IdleMoveOf(PlayerId player)
    {
        return IdleMove.Choose(_game.GetViewFor(player), _game.GetAvailableActions(player));
    }

    private void Send<T>(PlayerId player, MessageType type, uint requestId, T message)
    {
        _messenger.Send(player, new Envelope(type, requestId, ProtocolSerializer.Serialize(message)));
    }

    private abstract record Post
    {
        public sealed record Command(PlayerId Player, MatchCommand Message) : Post;

        public sealed record Rejoin(PlayerId Player) : Post;

        public sealed record TurnExpired(int StateVersion) : Post;
    }
}
