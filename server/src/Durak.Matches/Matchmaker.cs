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
        var join = new Search(participant, waitsAt: null);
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
        var refusal = terms is null ? QueueRefusalReason.TableClosed : terms.RefusalFor(await ReadProfileAsync(player, cancellationToken));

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

            Seat(participant, terms.Table);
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

    private void Seat(Participant participant, MatchTable table)
    {
        var waiting = _searches.Values.FirstOrDefault(search => search.WaitsAt?.Id == table.Id);
        if (waiting is null)
        {
            Wait(participant, table);
            return;
        }

        Stop(waiting.Participant.Player);
        if (matches.TryRejoin(waiting.Participant))
        {
            Wait(participant, table);
            return;
        }

        matches.Start(table, waiting.Participant, participant);
    }

    private void Wait(Participant participant, MatchTable table)
    {
        var search = new Search(participant, table);
        _searches[participant.Player] = search;
        search.BotTimer = time.CreateTimer(_ => PlayAgainstBot(search, table), null, options.BotDelay, Timeout.InfiniteTimeSpan);
    }

    private void PlayAgainstBot(Search search, MatchTable table)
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
                matches.Start(table, search.Participant);
            }
        }
    }

    private bool IsAbandoned(Search search)
    {
        return _searches.GetValueOrDefault(search.Participant.Player) != search;
    }

    private void Stop(PlayerId player)
    {
        if (_searches.Remove(player, out var search))
        {
            search.BotTimer?.Dispose();
        }
    }

    private sealed class Search(Participant participant, MatchTable? waitsAt)
    {
        public Participant Participant { get; } = participant;

        public MatchTable? WaitsAt { get; } = waitsAt;

        public ITimer? BotTimer { get; set; }
    }
}
