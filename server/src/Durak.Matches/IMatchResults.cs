namespace Durak.Matches;

public interface IMatchResults
{
    Task RecordAsync(MatchResult result, byte[] seed);
}
