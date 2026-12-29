namespace Durak.Contracts
{
    /// <summary>Names the command a <see cref="MatchAction"/> stands for. Values are part of the protocol: append only.</summary>
    public enum MatchActionKind
    {
        Attack = 0,
        Defend = 1,
        Take = 2,
        Done = 3,
        Transfer = 4,
        TakeBack = 5
    }
}
