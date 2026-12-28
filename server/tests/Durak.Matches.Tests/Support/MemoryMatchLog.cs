using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class MemoryMatchLog : IMatchLog
{
    private readonly List<MatchHeader> _headers = [];
    private readonly List<(int Seq, int Seat, GameCommand Command)> _commands = [];

    public Func<CancellationToken, Task> BeforeWrite { get; set; } = _ => Task.CompletedTask;

    public MatchHeader Header => Assert.Single(_headers);

    public IReadOnlyList<(int Seq, int Seat, GameCommand Command)> Commands => _commands;

    public async Task OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        _headers.Add(header);
    }

    public async Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        Assert.Equal(Header.MatchId, matchId);
        _commands.Add((sequence, seat, command));
    }
}
