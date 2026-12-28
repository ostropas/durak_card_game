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
    private readonly ImmutableArray<Seat> _seats;
    private readonly ImmutableArray<Seat> _humans;
    private readonly IPlayerMessenger _messenger;
    private readonly TimeProvider _time;
    private readonly MatchOptions _options;
    private readonly IRandomSource _botPace;
    private volatile bool _isOver;
    private bool _isDealt;
    private DateTimeOffset _dealtAt;
    private long _turnStartedAt;
    private ITimer? _seatingTimer;
    private ITimer? _turnTimer;
    private ITimer? _botTimer;

    public MatchHost(Guid id, DurakGame game, IReadOnlyCollection<Participant> participants, IPlayerMessenger messenger, TimeProvider time, MatchOptions options, IRandomSource botPace)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(messenger);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(botPace);

        Id = id;
        _game = game;
        _seats = [.. game.Seats.Select(player => new Seat(player, participants.SingleOrDefault(participant => participant.Player == player)))];
        _humans = [.. _seats.Where(seat => !seat.IsBot)];
        _messenger = messenger;
        _time = time;
        _options = options;
        _botPace = botPace;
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

    public async Task<MatchResult> RunAsync()
    {
        try
        {
            foreach (var seat in _humans)
            {
                Welcome(seat.Player);
            }

            _seatingTimer = _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.SeatingExpired()), null, _options.SeatingTime, Timeout.InfiniteTimeSpan);

            await foreach (var post in _mailbox.Reader.ReadAllAsync())
            {
                Handle(post);
            }

            return Result();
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

    private MatchResult Result()
    {
        var loser = _game.GetViewFor(_seats[0].Player).Loser;
        return new MatchResult(Id, _dealtAt, _time.GetUtcNow(), [.. _seats.Select(seat => new SeatResult(seat.IsBot ? null : seat.Player, OutcomeOf(seat.Player, loser)))]);
    }

    private static SeatOutcome OutcomeOf(PlayerId player, PlayerId? loser)
    {
        if (loser is null)
        {
            return SeatOutcome.Drawn;
        }

        return player == loser ? SeatOutcome.Lost : SeatOutcome.Won;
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

            case Post.Rejoin(var participant):
                ReturnSeat(participant);
                break;

            case Post.Disconnect(var participant):
                HoldSeat(participant);
                break;

            case Post.Leave(var participant):
                LeaveSeat(participant);
                break;

            case Post.TakeSeat(var participant):
                TakeSeat(FindSeat(participant));
                break;

            case Post.Concede(var player):
                EndAsConcededBy(player);
                break;

            case Post.SeatingExpired:
                Deal();
                break;

            case Post.BotTurn(var version):
                MoveForBot(version);
                break;

            case Post.TurnExpired(var version):
                MoveForIdlePlayer(version);
                break;
        }
    }

    private void Welcome(PlayerId player)
    {
        MatchSeat[] seats = [.. _seats.Select(seat => new MatchSeat(seat.IsBot))];

        Send(player, MessageType.MatchFound, NoRequest, new MatchFound(Id, seats));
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

    private void TakeSeat(Seat? seat)
    {
        if (seat is null)
        {
            return;
        }

        seat.IsAtTable = true;
        DealOnceEveryoneIsSeated();
    }

    private void DealOnceEveryoneIsSeated()
    {
        if (_humans.All(seat => seat.IsAtTable || seat.Status == SeatStatus.PlayedByBot))
        {
            Deal();
        }
    }

    private void Deal()
    {
        if (_isDealt)
        {
            return;
        }

        _isDealt = true;
        _dealtAt = _time.GetUtcNow();
        _seatingTimer?.Dispose();
        StartTurn();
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

    private void LeaveSeat(Participant participant)
    {
        if (FindSeat(participant) is { } seat)
        {
            SetStatus(seat, SeatStatus.PlayedByBot);
            DealOnceEveryoneIsSeated();
        }
    }

    private void HoldSeat(Participant participant)
    {
        if (FindSeat(participant) is not { Status: SeatStatus.Connected } seat)
        {
            return;
        }

        var returnTimer = _time.CreateTimer(_ => Leave(participant), null, _options.ReturnTime, Timeout.InfiniteTimeSpan);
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

    private void Execute(PlayerId player, MatchCommand command)
    {
        if (!_isDealt || command.StateVersion != StateVersion)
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

    private void EndAsConcededBy(PlayerId player)
    {
        // A client shows the end of a match only after its snapshot.
        Deal();

        var result = _game.Execute(player, new GameCommand.Concede());
        if (result.IsAccepted)
        {
            Advance(result.Events);
        }
    }

    private void MoveForIdlePlayer(int version)
    {
        if (version != StateVersion)
        {
            return;
        }

        foreach (var seat in _humans)
        {
            if (IdleMoveOf(seat.Player) is { } move)
            {
                Advance(_game.Execute(seat.Player, move).Events);
                return;
            }
        }
    }

    private void MoveForBot(int version)
    {
        if (version == StateVersion && ChooseBotMove() is var (player, move))
        {
            Advance(_game.Execute(player, move).Events);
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
        _turnTimer = _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.TurnExpired(version)), null, _options.TurnTime, Timeout.InfiniteTimeSpan);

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
        _botTimer ??= _time.CreateTimer(_ => _mailbox.Writer.TryWrite(new Post.BotTurn(version)), null, NextBotThinkTime(), Timeout.InfiniteTimeSpan);
    }

    private void StopBotTurn()
    {
        _botTimer?.Dispose();
        _botTimer = null;
    }

    private TimeSpan NextBotThinkTime()
    {
        var spread = (int)(_options.MaxBotThinkTime - _options.MinBotThinkTime).TotalMilliseconds;
        return _options.MinBotThinkTime + TimeSpan.FromMilliseconds(_botPace.NextBelow(spread + 1));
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
        return [.. _game.GetAvailableActions(player).Select(ContractMapping.ToContract)];
    }

    private SeatClock[] Clocks()
    {
        var left = _options.TurnTime - _time.GetElapsedTime(_turnStartedAt);
        var remaining = (int)Math.Max(left.TotalMilliseconds, 0);
        return
        [
            .. _humans
                .Where(seat => seat.Status != SeatStatus.PlayedByBot && IdleMoveOf(seat.Player) is not null)
                .Select(seat => new SeatClock(_seats.IndexOf(seat), remaining, (int)_options.TurnTime.TotalMilliseconds)),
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

    private sealed class Seat(PlayerId player, Participant? participant)
    {
        public PlayerId Player { get; } = player;

        public Participant? Participant { get; set; } = participant;

        public SeatStatus Status { get; set; } = participant is null ? SeatStatus.PlayedByBot : SeatStatus.Connected;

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

        public sealed record SeatingExpired : Post;

        public sealed record TurnExpired(int StateVersion) : Post;

        public sealed record BotTurn(int StateVersion) : Post;
    }
}
