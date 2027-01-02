using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class MemoryMatchLog : IMatchLog
{
    private readonly List<MatchHeader> _headers = [];
    private readonly List<(int Seq, int Seat, GameCommand Command)> _commands = [];
    private readonly List<(int Seq, PlayerId Player, long Price)> _charges = [];
    private readonly List<int> _takeovers = [];
    private readonly TaskCompletionSource _voided = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Func<CancellationToken, Task> BeforeWrite { get; set; } = _ => Task.CompletedTask;

    public Func<Task> AfterTakeover { get; set; } = () => Task.CompletedTask;

    public MatchHeader Header => Assert.Single(_headers);

    public IReadOnlyList<(int Seq, int Seat, GameCommand Command)> Commands => _commands;

    public IReadOnlyList<int> Takeovers => _takeovers;

    public int RulesVersion { get; set; } = DurakGame.RulesVersion;

    public bool IsSuperseded { get; set; }

    public Task Voided => _voided.Task;

    public bool IsVoid => Voided.IsCompleted;

    public IReadOnlyList<ChangedProfile> ChargedAtTheDeal { get; set; } = [];

    public IReadOnlyList<ChangedProfile> Refunded { get; set; } = [];

    public PlayerProfile Payer { get; set; } = new("Payer", long.MaxValue, 1000, 1, AvatarId.Gentleman, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt);

    public IReadOnlyList<(int Seq, PlayerId Player, long Price)> Charges => _charges;

    private int StateVersion => _commands.Count + _takeovers.Count;

    public async Task<IReadOnlyList<ChangedProfile>> OpenAsync(MatchHeader header, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        _headers.Add(header);
        return ChargedAtTheDeal;
    }

    public async Task AppendAsync(Guid matchId, int sequence, int seat, GameCommand command, CancellationToken cancellationToken)
    {
        await BeforeWrite(cancellationToken);
        Assert.Equal(Header.MatchId, matchId);
        Assert.Equal(StateVersion + 1, sequence);
        _commands.Add((sequence, seat, command));
    }

    public async Task<PlayerProfile?> TryAppendTakeBackAsync(Guid matchId, int sequence, int seat, PlayerId payer, long price, CancellationToken cancellationToken)
    {
        if (Payer.Coins < price)
        {
            return null;
        }

        await AppendAsync(matchId, sequence, seat, new GameCommand.TakeBack(), cancellationToken);
        _charges.Add((sequence, payer, price));
        return Payer = Payer with { Coins = Payer.Coins - price, Version = Payer.Version + 1 };
    }

    public Task<StoredMatch?> FindUnfinishedAsync(PlayerId player, CancellationToken cancellationToken)
    {
        var isUnfinished = !IsVoid && _headers.Any(header => header.Seats.Contains(player));
        return Task.FromResult(isUnfinished ? new StoredMatch(Header, RulesVersion, StateVersion, [.. _commands.Select(row => new StoredMove(row.Seat, row.Command))], Header.Seats.OfType<PlayerId>().ToDictionary(human => human, TestProfiles.Of), IsSuperseded) : null);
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

    public async Task<IReadOnlyList<ChangedProfile>?> TryVoidAsync(Guid matchId, int sequence, CancellationToken cancellationToken)
    {
        if (!await TryTakeOverAsync(matchId, sequence, cancellationToken))
        {
            return null;
        }

        _voided.SetResult();
        return Refunded;
    }
}
