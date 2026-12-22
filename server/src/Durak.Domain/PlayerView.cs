namespace Durak.Domain;

public sealed record PlayerView(
    IReadOnlyList<Card> Hand,
    IReadOnlyList<SeatView> Seats,
    IReadOnlyList<TableSlot> Table,
    Card Trump,
    int DeckCount,
    int DiscardCount,
    PlayerId Attacker,
    PlayerId Defender,
    GamePhase Phase,
    PlayerId? Loser);
