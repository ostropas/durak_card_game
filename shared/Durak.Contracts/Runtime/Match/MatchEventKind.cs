namespace Durak.Contracts
{
    /// <summary>Names what a <see cref="MatchEvent"/> reports. Values are part of the protocol: append only.</summary>
    public enum MatchEventKind
    {
        CardAttacked = 0,
        CardDefended = 1,
        TakeDeclared = 2,
        PlayerDone = 3,
        TrickBeaten = 4,
        CardsTaken = 5,
        CardsDrawn = 6,
        TurnChanged = 7,
        GameEnded = 8,
        Conceded = 9,
        CardTransferred = 10,
        CardTakenBack = 11
    }
}
