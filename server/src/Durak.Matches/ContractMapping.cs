using Durak.Domain;

namespace Durak.Matches;

internal static class ContractMapping
{
    public static Card ToDomain(this Contracts.Card card)
    {
        return new Card((Rank)card.Rank, (Suit)card.Suit);
    }

    public static Contracts.Card ToContract(this Card card)
    {
        return new Contracts.Card((Contracts.Rank)card.Rank, (Contracts.Suit)card.Suit);
    }

    public static Contracts.RejectionReason ToContract(this RejectionReason reason)
    {
        return (Contracts.RejectionReason)reason;
    }

    public static Contracts.MatchAction ToContract(this GameCommand command)
    {
        return command switch
        {
            GameCommand.Attack attack => new(Contracts.MatchActionKind.Attack, attack.Card.ToContract(), null),
            GameCommand.Defend defend => new(Contracts.MatchActionKind.Defend, defend.Card.ToContract(), defend.AttackCard.ToContract()),
            GameCommand.Transfer transfer => new(Contracts.MatchActionKind.Transfer, transfer.Card.ToContract(), null),
            GameCommand.Take => new(Contracts.MatchActionKind.Take, null, null),
            GameCommand.Done => new(Contracts.MatchActionKind.Done, null, null),
            GameCommand.TakeBack => new(Contracts.MatchActionKind.TakeBack, null, null, MatchHost.TakeBackPrice),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    public static Contracts.MatchEvent ToContract(this GameEvent gameEvent, IReadOnlyList<PlayerId> seats)
    {
        return gameEvent switch
        {
            GameEvent.CardAttacked e => new(Contracts.MatchEventKind.CardAttacked, seats.SeatOf(e.Player), e.Card.ToContract(), null, 0),
            GameEvent.CardDefended e => new(Contracts.MatchEventKind.CardDefended, seats.SeatOf(e.Player), e.Card.ToContract(), e.AttackCard.ToContract(), 0),
            GameEvent.CardTransferred e => new(Contracts.MatchEventKind.CardTransferred, seats.SeatOf(e.Player), e.Card.ToContract(), null, 0),
            GameEvent.CardTakenBack e => new(Contracts.MatchEventKind.CardTakenBack, seats.SeatOf(e.Player), e.Card.ToContract(), null, 0),
            GameEvent.TakeDeclared e => new(Contracts.MatchEventKind.TakeDeclared, seats.SeatOf(e.Player), null, null, 0),
            GameEvent.PlayerDone e => new(Contracts.MatchEventKind.PlayerDone, seats.SeatOf(e.Player), null, null, 0),
            GameEvent.TrickBeaten e => new(Contracts.MatchEventKind.TrickBeaten, null, null, null, e.CardCount),
            GameEvent.CardsTaken e => new(Contracts.MatchEventKind.CardsTaken, seats.SeatOf(e.Player), null, null, e.CardCount),
            GameEvent.CardsDrawn e => new(Contracts.MatchEventKind.CardsDrawn, seats.SeatOf(e.Player), null, null, e.CardCount),
            GameEvent.TurnChanged e => new(Contracts.MatchEventKind.TurnChanged, seats.SeatOf(e.Attacker), null, null, 0),
            GameEvent.PlayerConceded e => new(Contracts.MatchEventKind.Conceded, seats.SeatOf(e.Player), null, null, 0),
            GameEvent.GameEnded e => new(Contracts.MatchEventKind.GameEnded, seats.SeatOf(e.Loser), null, null, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(gameEvent)),
        };
    }

    public static Contracts.MatchView ToContract(this PlayerView view, PlayerId player, IReadOnlyList<PlayerId> seats)
    {
        return new Contracts.MatchView(
            seats.SeatOf(player),
            [.. view.Hand.Select(ToContract)],
            [.. view.Seats.Select(seat => seat.CardCount)],
            [.. view.Table.Select(slot => new Contracts.TableSlot(slot.Attack.ToContract(), slot.Defense?.ToContract()))],
            view.Trump.ToContract(),
            view.DeckCount,
            view.DiscardCount,
            seats.SeatOf(view.Attacker),
            seats.SeatOf(view.Defender),
            (Contracts.MatchPhase)view.Phase,
            seats.SeatOf(view.Loser));
    }

    private static int? SeatOf(this IReadOnlyList<PlayerId> seats, PlayerId? player)
    {
        return player is { } seated ? seats.SeatOf(seated) : null;
    }

    public static int SeatOf(this IReadOnlyList<PlayerId> seats, PlayerId player)
    {
        for (var seat = 0; seat < seats.Count; seat++)
        {
            if (seats[seat] == player)
            {
                return seat;
            }
        }

        throw new ArgumentException("The player has no seat in this game.", nameof(player));
    }
}
