using System.Collections.Immutable;
using System.Threading.Channels;
using Durak.Bots;
using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches;

public sealed class MatchHost
{
    public const long TakeBackPrice = 25;

    private const uint NoRequest = 0;

    private readonly Channel<Post> _mailbox = Channel.CreateUnbounded<Post>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly MatchTable _table;
    private readonly DurakGame _game;
    private readonly byte[] _seed;
    private readonly ImmutableArray<Seat> _seats;
    private readonly ImmutableArray<Seat> _humans;
    private readonly IPlayerMessenger _messenger;
    private readonly IMatchLog _log;
    private readonly TimeProvider _time;
    private readonly MatchOptions _options;
    private readonly IRandomSource _botPace;
    private volatile bool _isOver;
    private bool _isVoid;
    private bool _isDealt;
    private long _turnStartedAt;
    private ITimer? _seatingTimer;
    private ITimer? _turnTimer;
    private ITimer? _botTimer;

    public MatchHost(Guid id, MatchTable table, DurakGame game, byte[] seed, IReadOnlyCollection<SeatedPlayer> players, IPlayerMessenger messenger, IMatchLog log, TimeProvider time, MatchOptions options, IRandomSource botPace)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(messenger);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(botPace);

        Id = id;
        _table = table;
        _game = game;
        _seed = seed;
        _seats = [.. game.Seats.Select(player => new Seat(player, players.SingleOrDefault(seated => seated.Participant.Player == player)))];
        _humans = [.. _seats.Where(seat => !seat.IsBot)];
        _messenger = messenger;
        _log = log;
        _time = time;
        _options = options;
        _botPace = botPace;
        IsTutorial = Tutorial.IsDealtFrom(seed);
    }

    public Guid Id { get; }

    public bool IsTutorial { get; }

    public int StateVersion { get; private set; }

    public bool IsOver => _isOver;

    public Task Ended => _ended.Task;

    public bool TryPost(PlayerId player, MatchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return _mailbox.Writer.TryWrite(new Post.Command(player, command));
    }

    public bool TryRejoin(Participant participant)
    {
        return _mailbox.Writer.TryWrite(new Post.Rejoin(participant));
    }

    public void Disconnect(Participant participant)
    {
        _mailbox.Writer.TryWrite(new Post.Disconnect(participant));
    }

    public void Leave(Participant participant)
    {
        _mailbox.Writer.TryWrite(new Post.Leave(participant));
    }

    public void TakeSeat(Participant participant)
    {
        _mailbox.Writer.TryWrite(new Post.TakeSeat(participant));
    }

    public void Concede(PlayerId player)
    {
        _mailbox.Writer.TryWrite(new Post.Concede(player));
    }

    public void Abandon()
    {
        _mailbox.Writer.TryWrite(new Post.Abandon());
        Close();
    }

    public Task<MatchResult?> RunAsync()
    {
        return RunAsync(OpenTable);
    }

    public Task<MatchResult?> ResumeAsync(int stateVersion)
    {
        return RunAsync(() => ReopenTable(stateVersion));
    }

    private async Task<MatchResult?> RunAsync(Action begin)
    {
        try
        {
            begin();

            await foreach (var post in _mailbox.Reader.ReadAllAsync())
            {
                await HandleAsync(post);
            }

            return _isVoid ? null : MatchResult.Of(Id, _game, HumansBySeat(), _time.GetUtcNow());
        }
        finally
        {
            Close();
            _seatingTimer?.Dispose();
            _turnTimer?.Dispose();
            StopBotTurn();
            foreach (var seat in _humans)
            {
                seat.ReturnTimer?.Dispose();
            }

            _ended.SetResult();
        }
    }

    private void OpenTable()
    {
        foreach (var seat in _humans)
        {
            Welcome(seat.Player);
        }

        _seatingTimer = _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.SeatingExpired()), null, _options.SeatingTime, Timeout.InfiniteTimeSpan);
    }

    private void ReopenTable(int stateVersion)
    {
        StateVersion = stateVersion;
        _isDealt = true;
        StartTurn();
        foreach (var seat in _humans)
        {
            HoldSeat(seat);
        }
    }

    private PlayerId?[] HumansBySeat()
    {
        return [.. _seats.Select(seat => seat.IsBot ? (PlayerId?)null : seat.Player)];
    }

    private void Close()
    {
        _isOver = true;
        _mailbox.Writer.TryComplete();
    }

    private async Task HandleAsync(Post post)
    {
        if (_isVoid)
        {
            TurnAwayFromVoidMatch(post);
            return;
        }

        switch (post)
        {
            case Post.Command(var player, var command):
                await ExecuteAsync(player, command);
                break;

            case Post.Rejoin(var participant):
                ReturnSeat(participant);
                break;

            case Post.Disconnect(var participant):
                HoldSeat(FindSeat(participant));
                break;

            case Post.Leave(var participant):
                await LeaveSeatAsync(participant);
                break;

            case Post.TakeSeat(var participant):
                await TakeSeatAsync(FindSeat(participant));
                break;

            case Post.Concede(var player):
                await EndAsConcededByAsync(player);
                break;

            case Post.Abandon:
                await VoidAsync();
                break;

            case Post.SeatingExpired:
                await DealAsync();
                break;

            case Post.BotTurn(var version):
                await MoveForBotAsync(version);
                break;

            case Post.TurnExpired(var version):
                await MoveForIdlePlayerAsync(version);
                break;
        }
    }

    private void Welcome(PlayerId player)
    {
        MatchSeat[] seats = [.. _seats.Select(seat => new MatchSeat(seat.IsBot, seat.Profile))];

        Send(player, MessageType.MatchFound, NoRequest, new MatchFound(Id, seats, _table.Id, _game.Seats.SeatOf(player), IsTutorial));
        if (_isDealt)
        {
            SendSnapshot(player);
        }
    }

    private void SendSnapshot(PlayerId player)
    {
        SeatStatus[] statuses = [.. _seats.Select(seat => seat.Status)];

        Send(player, MessageType.MatchSnapshot, NoRequest, new MatchSnapshot(StateVersion, View(player), Actions(player), Clocks(), statuses));
    }

    private async Task TakeSeatAsync(Seat? seat)
    {
        if (seat is null)
        {
            return;
        }

        seat.IsAtTable = true;
        await DealOnceEveryoneIsSeatedAsync();
    }

    private async Task DealOnceEveryoneIsSeatedAsync()
    {
        if (_humans.All(seat => seat.IsAtTable || seat.Status == SeatStatus.PlayedByBot))
        {
            await DealAsync();
        }
    }

    private async Task DealAsync()
    {
        if (_isDealt)
        {
            return;
        }

        var header = new MatchHeader(Id, _seed, _time.GetUtcNow(), HumansBySeat(), _table);
        IReadOnlyList<ChangedProfile> charged = [];
        await WriteAsync(async limit => charged = await _log.OpenAsync(header, limit));
        _isDealt = true;
        _seatingTimer?.Dispose();
        StartTurn();
        foreach (var (player, profile) in charged)
        {
            _messenger.Send(player, profile.ToEnvelope());
        }

        foreach (var seat in _humans)
        {
            SendSnapshot(seat.Player);
        }
    }

    private void ReturnSeat(Participant participant)
    {
        var seat = _seats[_game.Seats.SeatOf(participant.Player)];
        seat.Participant = participant;
        SetStatus(seat, SeatStatus.Connected);
        Welcome(participant.Player);
    }

    private async Task LeaveSeatAsync(Participant participant)
    {
        if (FindSeat(participant) is not { } seat)
        {
            return;
        }

        if (IsTutorial)
        {
            await VoidAsync();
            return;
        }

        SetStatus(seat, SeatStatus.PlayedByBot);
        await DealOnceEveryoneIsSeatedAsync();
    }

    private async Task VoidAsync()
    {
        if (_game.GetViewFor(_game.Seats[0]).Phase == GamePhase.Finished)
        {
            return;
        }

        if (_isDealt)
        {
            await WriteAsync(limit => _log.TryVoidAsync(Id, StateVersion + 1, limit));
        }

        _isVoid = true;
        Close();
    }

    private void TurnAwayFromVoidMatch(Post post)
    {
        if (post is Post.Rejoin(var participant))
        {
            // The client reconnects and learns from the next Welcome that it has no match.
            _messenger.Disconnect(participant.Player);
        }
    }

    private void HoldSeat(Seat? seat)
    {
        if (seat is not { Status: SeatStatus.Connected, Participant: { } participant })
        {
            return;
        }

        var returnTime = IsTutorial ? _options.TutorialReturnTime : _options.ReturnTime;
        var returnTimer = _time.CreateTimer(_ => Leave(participant), null, returnTime, Timeout.InfiniteTimeSpan);
        SetStatus(seat, SeatStatus.Disconnected);
        seat.ReturnTimer = returnTimer;
    }

    // The player may hold the seat through a new connection by the time the old one is found dead.
    private Seat? FindSeat(Participant participant)
    {
        return _humans.SingleOrDefault(seat => seat.Participant == participant);
    }

    private void SetStatus(Seat seat, SeatStatus status)
    {
        if (seat.Status == status)
        {
            return;
        }

        seat.ReturnTimer?.Dispose();
        seat.Status = status;
        EnsureBotTurn();

        var changed = new SeatStatusChanged(_seats.IndexOf(seat), status);
        foreach (var other in _humans.Where(other => other != seat))
        {
            Send(other.Player, MessageType.SeatStatusChanged, NoRequest, changed);
        }
    }

    private async Task ExecuteAsync(PlayerId player, MatchCommand command)
    {
        if (!_isDealt || command.StateVersion != StateVersion)
        {
            Reply(player, command, new CommandReply(CommandOutcome.Stale, null));
            return;
        }

        if (Check(player, command.Command) is { } rejection)
        {
            Reply(player, command, new CommandReply(CommandOutcome.Rejected, rejection.ToContract()));
            return;
        }

        if (command.Command is GameCommand.TakeBack)
        {
            await TakeBackAsync(player, command);
            return;
        }

        var events = await PlayAsync(player, command.Command);
        Reply(player, command, new CommandReply(CommandOutcome.Accepted, null));
        Advance(events);
    }

    private Domain.RejectionReason? Check(PlayerId player, GameCommand command)
    {
        return _game.Check(player, command) ?? (IsTutorial && !Offer(player).Contains(command) ? Domain.RejectionReason.NotYourTurn : null);
    }

    private IReadOnlyList<GameCommand> Offer(PlayerId player)
    {
        var available = _game.GetAvailableActions(player);
        return IsTutorial ? Tutorial.Offer(_game.GetViewFor(player), available) : available;
    }

    private async Task TakeBackAsync(PlayerId player, MatchCommand command)
    {
        PlayerProfile? payer = null;
        await WriteAsync(async limit => payer = await _log.TryAppendTakeBackAsync(Id, StateVersion + 1, _game.Seats.SeatOf(player), player, TakeBackPrice, limit));
        if (payer is null)
        {
            Reply(player, command, new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.TakeBackUnavailable));
            return;
        }

        var events = _game.Execute(player, command.Command).Events;
        Reply(player, command, new CommandReply(CommandOutcome.Accepted, null));
        _messenger.Send(player, payer.ToEnvelope());
        Advance(events);
    }

    private async Task<IReadOnlyList<GameEvent>> PlayAsync(PlayerId player, GameCommand command)
    {
        await WriteAsync(limit => _log.AppendAsync(Id, StateVersion + 1, _game.Seats.SeatOf(player), command, limit));
        return _game.Execute(player, command).Events;
    }

    // A write that failed or ran out of time may still have reached the log, so the match cannot go on from here: the exception ends it.
    private async Task WriteAsync(Func<CancellationToken, Task> write)
    {
        var limit = new CancellationTokenSource(_options.LogTimeout, _time);

        // The wait has a limit of its own: a driver can take a minute to give up a connection that no longer answers.
        await write(limit.Token).WaitAsync(_options.LogTimeout, _time);

        // Not a using: when the wait ends first, disposing would stop the timer that is about to cancel the abandoned write.
        limit.Dispose();
    }

    private async Task EndAsConcededByAsync(PlayerId player)
    {
        // A client shows the end of a match only after its snapshot.
        await DealAsync();

        var concede = new GameCommand.Concede();
        if (_game.Check(player, concede) is null)
        {
            Advance(await PlayAsync(player, concede));
        }
    }

    private async Task MoveForIdlePlayerAsync(int version)
    {
        if (version != StateVersion)
        {
            return;
        }

        foreach (var seat in _humans)
        {
            if (IdleMoveOf(seat.Player) is { } move)
            {
                Advance(await PlayAsync(seat.Player, move));
                return;
            }
        }
    }

    private async Task MoveForBotAsync(int version)
    {
        if (version == StateVersion && ChooseBotMove() is var (player, move))
        {
            Advance(await PlayAsync(player, move));
        }
    }

    private (PlayerId Player, GameCommand Move)? ChooseBotMove()
    {
        foreach (var seat in _seats.Where(IsBotToMove))
        {
            if (EasyBot.Choose(_game.GetViewFor(seat.Player), _game.GetAvailableActions(seat.Player)) is { } move)
            {
                return (seat.Player, move);
            }
        }

        return null;
    }

    private bool IsBotToMove(Seat seat)
    {
        // With nobody at the table the match goes on at the pace of the turn timer, so that a player can still return to it.
        return seat.IsBot || (seat.Status == SeatStatus.PlayedByBot && _humans.Any(human => human.Status != SeatStatus.PlayedByBot));
    }

    private void Advance(IReadOnlyList<GameEvent> events)
    {
        StateVersion++;
        StartTurn();

        if (events.OfType<GameEvent.GameEnded>().Any())
        {
            // Before the last update: a player who has seen it may ask for a new match at once.
            Close();
        }

        SendUpdates(events);
    }

    private void StartTurn()
    {
        var version = StateVersion;
        _turnTimer?.Dispose();
        _turnStartedAt = _time.GetTimestamp();
        if (!IsTutorial)
        {
            _turnTimer = _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.TurnExpired(version)), null, _table.TurnTime, Timeout.InfiniteTimeSpan);
        }

        StopBotTurn();
        EnsureBotTurn();
    }

    private void EnsureBotTurn()
    {
        if (!_isDealt || ChooseBotMove() is null)
        {
            StopBotTurn();
            return;
        }

        var version = StateVersion;
        _botTimer ??= _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.BotTurn(version)), null, NextBotDelay(), Timeout.InfiniteTimeSpan);
    }

    private void StopBotTurn()
    {
        _botTimer?.Dispose();
        _botTimer = null;
    }

    private TimeSpan NextBotDelay()
    {
        if (IsTakeBackOffered())
        {
            return _options.TakeBackTime;
        }

        var spread = (int)(_options.MaxBotThinkTime - _options.MinBotThinkTime).TotalMilliseconds;
        return _options.MinBotThinkTime + TimeSpan.FromMilliseconds(_botPace.NextBelow(spread + 1));
    }

    private bool IsTakeBackOffered()
    {
        return _humans.Any(seat => seat.Status != SeatStatus.PlayedByBot && Offer(seat.Player).Any(move => move is GameCommand.TakeBack));
    }

    private void Reply(PlayerId player, MatchCommand command, CommandReply reply)
    {
        Send(player, MessageType.CommandReply, command.RequestId, reply);
    }

    private void SendUpdates(IReadOnlyList<GameEvent> gameEvents)
    {
        MatchEvent[] events = [.. gameEvents.Select(gameEvent => gameEvent.ToContract(_game.Seats))];

        foreach (var seat in _humans)
        {
            var update = new MatchUpdate(StateVersion, events, View(seat.Player), Actions(seat.Player), Clocks());
            Send(seat.Player, MessageType.MatchUpdate, NoRequest, update);
        }
    }

    private MatchView View(PlayerId player)
    {
        return _game.GetViewFor(player).ToContract(player, _game.Seats);
    }

    private MatchAction[] Actions(PlayerId player)
    {
        return [.. Offer(player).Select(ContractMapping.ToContract)];
    }

    private SeatClock[] Clocks()
    {
        if (IsTutorial)
        {
            return [];
        }

        var left = _table.TurnTime - _time.GetElapsedTime(_turnStartedAt);
        var remaining = (int)Math.Max(left.TotalMilliseconds, 0);
        return
        [
            .. _humans
                .Where(seat => seat.Status != SeatStatus.PlayedByBot && IdleMoveOf(seat.Player) is not null)
                .Select(seat => new SeatClock(_seats.IndexOf(seat), remaining, (int)_table.TurnTime.TotalMilliseconds)),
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

    private sealed class Seat(PlayerId player, SeatedPlayer? seated)
    {
        public PlayerId Player { get; } = player;

        public PublicProfile? Profile { get; } = seated?.Profile;

        public Participant? Participant { get; set; } = seated?.Participant;

        public SeatStatus Status { get; set; } = seated is null ? SeatStatus.PlayedByBot : SeatStatus.Connected;

        public bool IsBot => Participant is null;

        public bool IsAtTable { get; set; }

        public ITimer? ReturnTimer { get; set; }
    }

    private abstract record Post
    {
        public sealed record Command(PlayerId Player, MatchCommand Message) : Post;

        public sealed record Rejoin(Participant Participant) : Post;

        public sealed record Disconnect(Participant Participant) : Post;

        public sealed record Leave(Participant Participant) : Post;

        public sealed record TakeSeat(Participant Participant) : Post;

        public sealed record Concede(PlayerId Player) : Post;

        public sealed record Abandon : Post;

        public sealed record SeatingExpired : Post;

        public sealed record TurnExpired(int StateVersion) : Post;

        public sealed record BotTurn(int StateVersion) : Post;
    }
}
