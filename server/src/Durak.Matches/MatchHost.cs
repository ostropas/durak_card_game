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
    private readonly DurakGame _game;
    private readonly ImmutableArray<PlayerId> _bots;
    private readonly ImmutableArray<PlayerId> _humans;
    private readonly IPlayerMessenger _messenger;

    private int _stateVersion;

    public MatchHost(DurakGame game, IReadOnlyCollection<PlayerId> bots, IPlayerMessenger messenger)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(bots);
        ArgumentNullException.ThrowIfNull(messenger);

        _game = game;
        _bots = [.. game.Seats.Where(bots.Contains)];
        _humans = [.. game.Seats.Except(_bots)];
        _messenger = messenger;
    }

    public bool TryPost(PlayerId player, MatchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return _mailbox.Writer.TryWrite(new Post(player, command));
    }

    public async Task RunAsync()
    {
        try
        {
            foreach (var player in _humans)
            {
                Send(player, MessageType.MatchSnapshot, NoRequest, new MatchSnapshot(_stateVersion, View(player), Actions(player)));
            }

            PostBotMoves();

            await foreach (var (player, command) in _mailbox.Reader.ReadAllAsync())
            {
                Handle(player, command);
            }
        }
        finally
        {
            _mailbox.Writer.TryComplete();
        }
    }

    private void Handle(PlayerId player, MatchCommand command)
    {
        if (command.StateVersion != _stateVersion)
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

        _stateVersion++;
        Reply(player, command, new CommandReply(CommandOutcome.Accepted, null));
        SendUpdates(result.Events);

        if (result.Events.OfType<GameEvent.GameEnded>().Any())
        {
            _mailbox.Writer.Complete();
            return;
        }

        PostBotMoves();
    }

    private void PostBotMoves()
    {
        foreach (var bot in _bots)
        {
            var move = EasyBot.Choose(_game.GetViewFor(bot), _game.GetAvailableActions(bot));
            if (move is not null)
            {
                TryPost(bot, new MatchCommand(NoRequest, _stateVersion, move));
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
            Send(player, MessageType.MatchUpdate, NoRequest, new MatchUpdate(_stateVersion, events, View(player), Actions(player)));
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

    private void Send<T>(PlayerId player, MessageType type, uint requestId, T message)
    {
        _messenger.Send(player, new Envelope(type, requestId, ProtocolSerializer.Serialize(message)));
    }

    private readonly record struct Post(PlayerId Player, MatchCommand Command);
}
