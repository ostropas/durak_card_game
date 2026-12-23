using Durak.Domain;

namespace Durak.Matches;

public sealed class Matchmaker(MatchRegistry matches, TimeProvider time, MatchOptions options)
{
    private readonly Lock _gate = new();
    private Search? _waiting;

    public void Join(PlayerId player, object connection)
    {
        lock (_gate)
        {
            if (matches.TryRejoin(player))
            {
                return;
            }

            var waiting = _waiting;
            StopWaiting();
            if (waiting is null || waiting.Player == player)
            {
                Wait(player, connection);
                return;
            }

            matches.Start(waiting.Player, player);
        }
    }

    public void Leave(object connection)
    {
        lock (_gate)
        {
            if (_waiting?.Connection == connection)
            {
                StopWaiting();
            }
        }
    }

    private void Wait(PlayerId player, object connection)
    {
        var search = new Search(player, connection);
        _waiting = search;
        search.BotTimer = time.CreateTimer(_ => PlayAgainstBot(search), null, options.BotDelay, Timeout.InfiniteTimeSpan);
    }

    private void PlayAgainstBot(Search search)
    {
        lock (_gate)
        {
            if (_waiting == search)
            {
                StopWaiting();
                matches.Start(search.Player);
            }
        }
    }

    private void StopWaiting()
    {
        _waiting?.BotTimer?.Dispose();
        _waiting = null;
    }

    private sealed class Search(PlayerId player, object connection)
    {
        public PlayerId Player { get; } = player;

        public object Connection { get; } = connection;

        public ITimer? BotTimer { get; set; }
    }
}
