using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class MemoryMatchLog : IMatchLog
{
    private readonly List<MatchHeader> _headers = [];
    private readonly List<(int Seq, int Seat, GameCommand Command)> _commands = [];
    private readonly List<int> _takeovers = [];

    public Func<CancellationToken, Task> BeforeWrite { get; set; } = _ => Task.CompletedTask;

    public Func<Task> AfterTakeover { get; set; } = () => Task.CompletedTask;

    public MatchHeader Header => Assert.Single(_headers);

    public IReadOnlyList<(int Seq, int Seat, GameCommand Command)> Commands => _commands;

    public IReadOnlyList<int> Takeovers => _takeovers;

    public int RulesVersion { get; set; } = DurakGame.RulesVersion;

    public bool IsSuperseded { get; set; }

    public bool IsVoid { get; private set; }

    private int StateVersion => _commands.Count + _takeovers.Count;

    public async Task OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        _headers.Add(header);
    }

    public async Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        Assert.Equal(Header.MatchId, matchId);
        Assert.Equal(StateVersion + 1, sequence);
        _commands.Add((sequence, seat, command));
    }

    public Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken)
    {
        var isUnfinished = !IsVoid && _headers.Any(header => header.Seats.Contains(player));
        return Task.FromResult(isUnfinished ? new StoredMatch(Header, RulesVersion, StateVersion, [.. _commands.Select(row => new StoredMove(row.Seat, row.Command))], IsSuperseded) : null);
    }

    public async Task<bool> TryTakeOverAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        Assert.Equal(Header.MatchId, matchId);
        if (sequence != StateVersion + 1)
        {
            return false;
        }

        _takeovers.Add(sequence);
        await AfterTakeover();
        return true;
    }

    public async Task<bool> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        return IsVoid = await TryTakeOverAsync(matchId, sequence, cancellationToken);
    }
}
