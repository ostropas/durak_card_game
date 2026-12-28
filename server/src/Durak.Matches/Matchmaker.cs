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
            if (matches.TryRejoin(new Participant(player, connection)))
            {
                return;
            }

            var waiting = _waiting;
            StopWaiting();
            if (waiting is null || waiting.Participant.Player == player || matches.TryRejoin(waiting.Participant))
            {
                Wait(new Participant(player, connection));
                return;
            }

            matches.Start(waiting.Participant, new Participant(player, connection));
        }
    }

    public void Leave(object connection)
    {
        lock (_gate)
        {
            if (_waiting?.Participant.Connection == connection)
            {
                StopWaiting();
            }
        }
    }

    private void Wait(Participant participant)
    {
        var search = new Search(participant);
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
                if (!matches.TryRejoin(search.Participant))
                {
                    matches.Start(search.Participant);
                }
            }
        }
    }

    private void StopWaiting()
    {
        _waiting?.BotTimer?.Dispose();
        _waiting = null;
    }

    private sealed class Search(Participant participant)
    {
        public Participant Participant { get; } = participant;

        public ITimer? BotTimer { get; set; }
    }
}
