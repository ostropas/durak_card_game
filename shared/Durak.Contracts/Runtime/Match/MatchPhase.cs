namespace Durak.Contracts
{
    /// <summary>The stage of the current bout. Values are part of the protocol: append only.</summary>
    public enum MatchPhase
    {
        Attack = 0,
        Taking = 1,
        Finished = 2
    }
}
