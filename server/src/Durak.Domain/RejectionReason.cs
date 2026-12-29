namespace Durak.Domain;

public enum RejectionReason
{
    GameFinished,
    NotSeated,
    NotYourTurn,
    CardNotInHand,
    RankNotOnTable,
    AttackLimitReached,
    NoSuchAttack,
    DoesNotBeat,
    AlreadyTaking,
    NothingToTake,
    EmptyTable,
    UndefendedCards,
    DefenseStarted,
    TakeBackUnavailable,
}
