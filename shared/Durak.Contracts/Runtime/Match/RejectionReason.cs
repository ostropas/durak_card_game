namespace Durak.Contracts
{
    /// <summary>The rule a rejected command broke. Values are part of the protocol: append only.</summary>
    public enum RejectionReason
    {
        GameFinished = 0,
        NotSeated = 1,
        NotYourTurn = 2,
        CardNotInHand = 3,
        RankNotOnTable = 4,
        AttackLimitReached = 5,
        NoSuchAttack = 6,
        DoesNotBeat = 7,
        AlreadyTaking = 8,
        NothingToTake = 9,
        EmptyTable = 10,
        UndefendedCards = 11,
        DefenseStarted = 12,
        TakeBackUnavailable = 13
    }
}
