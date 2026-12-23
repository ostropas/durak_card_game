namespace Durak.Contracts
{
    /// <summary>What became of a match command. Values are part of the protocol: append only.</summary>
    public enum CommandOutcome
    {
        Accepted = 0,
        Stale = 1,
        Rejected = 2
    }
}
