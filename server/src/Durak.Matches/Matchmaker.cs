using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches;

public sealed class Matchmaker(MatchRegistry matches, ITableCatalog tables, IPlayerProfiles players, TimeProvider time, MatchOptions options)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<PlayerId, Search> _searches = [];

    public async Task<QueueRefusalReason?> JoinAsync(PlayerId player, object connection, int? tableId, CancellationToken cancellationToken)
    {
        var participant = new Participant(player, connection);
        var join = new Search(participant);
        lock (_gate)
        {
            Stop(player);
            if (matches.TryRejoin(participant))
            {
                return null;
            }

            if (tableId is null)
            {
                return QueueRefusalReason.NoRunningMatch;
            }

            _searches[player] = join;
        }

        var terms = await tables.FindOpenAsync(tableId.Value, cancellationToken);
        var profile = await ReadProfileAsync(player, cancellationToken);
        var refusal = terms is null ? QueueRefusalReason.TableClosed : terms.RefusalFor(profile);

        lock (_gate)
        {
            if (IsAbandoned(join))
            {
                return null;
            }

            Stop(player);
            if (matches.TryRejoin(participant))
            {
                return null;
            }

            if (terms is null || refusal is not null)
            {
                return refusal;
            }

            Seat(new SeatedPlayer(participant, profile.ToPublic()), terms.Table);
            return null;
        }
    }

    public void Leave(object connection)
    {
        lock (_gate)
        {
            if (_searches.Values.FirstOrDefault(search => search.Participant.Connection == connection) is { } search)
            {
                Stop(search.Participant.Player);
            }
        }
    }

    private async Task<PlayerProfile> ReadProfileAsync(PlayerId player, CancellationToken cancellationToken)
    {
        return await players.FindProfileAsync(player, cancellationToken) ?? throw new InvalidOperationException($"Player {player.Value} has no profile.");
    }

    private void Seat(SeatedPlayer player, MatchTable table)
    {
        var waiting = _searches.Values.OfType<Waiting>().FirstOrDefault(search => search.Table.Id == table.Id);
        if (waiting is null)
        {
            Wait(player, table);
            return;
        }

        Stop(waiting.Participant.Player);
        if (matches.TryRejoin(waiting.Participant))
        {
            Wait(player, table);
            return;
        }

        matches.Start(table, waiting.Player, player);
    }

    private void Wait(SeatedPlayer player, MatchTable table)
    {
        var search = new Waiting(player, table);
        _searches[player.Participant.Player] = search;
        search.BotTimer = time.CreateTimer(_ => PlayAgainstBot(search), null, options.BotDelay, Timeout.InfiniteTimeSpan);
    }

    private void PlayAgainstBot(Waiting search)
    {
        lock (_gate)
        {
            if (IsAbandoned(search))
            {
                return;
            }

            Stop(search.Participant.Player);
            if (!matches.TryRejoin(search.Participant))
            {
                matches.Start(search.Table, search.Player);
            }
        }
    }

    private bool IsAbandoned(Search search)
    {
        return _searches.GetValueOrDefault(search.Participant.Player) != search;
    }

    private void Stop(PlayerId player)
    {
        if (_searches.Remove(player, out var search) && search is Waiting waiting)
        {
            waiting.BotTimer?.Dispose();
        }
    }

    private class Search(Participant participant)
    {
        public Participant Participant { get; } = participant;
    }

    private sealed class Waiting(SeatedPlayer player, MatchTable table) : Search(player.Participant)
    {
        public SeatedPlayer Player { get; } = player;

        public MatchTable Table { get; } = table;

        public ITimer? BotTimer { get; set; }
    }
}
