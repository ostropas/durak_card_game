using System.Collections.Immutable;

namespace Durak.Domain;

public sealed class DurakGame
{
    public const int RulesVersion = 2;

    private const int MinSeats = 2;
    private const int MaxSeats = 6;
    private const int HandSize = 6;
    private const int MaxAttackCards = 6;
    private const int FirstTrickMaxAttackCards = 5;
    private const int MaxTakeBacks = 3;

    private readonly ImmutableArray<PlayerId> _seats;
    private readonly ImmutableArray<Card> _deck;
    private readonly Card _trump;

    private ImmutableArray<ImmutableArray<Card>> _hands;
    private ImmutableArray<TableSlot> _table = [];
    private ImmutableHashSet<int> _done = [];
    private ImmutableStack<PlayedCard> _playedSinceAnswer = [];
    private ImmutableArray<int> _takeBacks;
    private int _drawn;
    private int _discarded;
    private int _attacker;
    private int _defender;
    private GamePhase _phase = GamePhase.Attack;
    private bool _firstTrick = true;
    private PlayerId? _loser;

    private DurakGame(ImmutableArray<PlayerId> seats, ImmutableArray<Card> deck, IRandomSource rng)
    {
        _seats = seats;
        _deck = deck;
        _trump = deck[^1];
        _takeBacks = [.. seats.Select(_ => 0)];

        var hands = seats.Select(_ => ImmutableArray.CreateBuilder<Card>(HandSize)).ToArray();
        for (var round = 0; round < HandSize; round++)
        {
            foreach (var hand in hands)
            {
                hand.Add(deck[_drawn++]);
            }
        }

        _hands = [.. hands.Select(hand => hand.MoveToImmutable())];
        _attacker = LowestTrumpHolder() ?? rng.NextBelow(seats.Length);
        _defender = NextWithCards(_attacker + 1);
    }

    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IRandomSource rng)
    {
        ArgumentNullException.ThrowIfNull(rng);

        return Create(seats, StandardDeck.Shuffle(rng), rng);
    }

    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IReadOnlyList<Card> deck, IRandomSource rng)
    {
        ArgumentNullException.ThrowIfNull(seats);
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(rng);

        if (seats.Count is < MinSeats or > MaxSeats)
        {
            throw new ArgumentException($"A game seats {MinSeats} to {MaxSeats} players.", nameof(seats));
        }

        if (seats.Distinct().Count() != seats.Count)
        {
            throw new ArgumentException("Every seat needs a different player.", nameof(seats));
        }

        if (deck.Count < seats.Count * HandSize)
        {
            throw new ArgumentException("The deck is too small to deal every hand.", nameof(deck));
        }

        if (deck.Distinct().Count() != deck.Count)
        {
            throw new ArgumentException("The deck repeats a card.", nameof(deck));
        }

        return new DurakGame([.. seats], [.. deck], rng);
    }

    public IReadOnlyList<PlayerId> Seats => _seats;

    public RejectionReason? Check(PlayerId player, GameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return Validate(_seats.IndexOf(player), command);
    }

    public CommandResult Execute(PlayerId player, GameCommand command)
    {
        if (Check(player, command) is { } rejection)
        {
            return CommandResult.Rejected(rejection);
        }

        var events = new List<GameEvent>();
        Apply(_seats.IndexOf(player), command, events);
        if (_phase != GamePhase.Finished)
        {
            FinishTrickIfSettled(events);
        }

        return CommandResult.Accepted(events);
    }

    public IReadOnlyList<GameCommand> GetAvailableActions(PlayerId player)
    {
        var seat = _seats.IndexOf(player);
        if (seat < 0)
        {
            return [];
        }

        return [.. Candidates(seat).Where(command => Validate(seat, command) is null)];
    }

    public PlayerView GetViewFor(PlayerId player)
    {
        var seat = _seats.IndexOf(player);
        if (seat < 0)
        {
            throw new ArgumentException("The player has no seat in this game.", nameof(player));
        }

        return new PlayerView(
            _hands[seat],
            [.. _seats.Select((id, index) => new SeatView(id, _hands[index].Length))],
            _table,
            _trump,
            _deck.Length - _drawn,
            _discarded,
            _seats[_attacker],
            _seats[_defender],
            _phase,
            _loser);
    }

    private IEnumerable<GameCommand> Candidates(int seat)
    {
        foreach (var card in _hands[seat])
        {
            yield return new GameCommand.Attack(card);
            yield return new GameCommand.Transfer(card);

            foreach (var slot in _table)
            {
                if (slot.Defense is null)
                {
                    yield return new GameCommand.Defend(slot.Attack, card);
                }
            }
        }

        yield return new GameCommand.Take();
        yield return new GameCommand.Done();
        yield return new GameCommand.TakeBack();
    }

    private RejectionReason? Validate(int seat, GameCommand command)
    {
        if (_phase == GamePhase.Finished)
        {
            return RejectionReason.GameFinished;
        }

        if (seat < 0)
        {
            return RejectionReason.NotSeated;
        }

        return command switch
        {
            GameCommand.Attack attack => ValidateAttack(seat, attack.Card),
            GameCommand.Defend defend => ValidateDefend(seat, defend.AttackCard, defend.Card),
            GameCommand.Transfer transfer => ValidateTransfer(seat, transfer.Card),
            GameCommand.Take => ValidateTake(seat),
            GameCommand.Done => ValidateDone(seat),
            GameCommand.TakeBack => ValidateTakeBack(seat),
            GameCommand.Concede => null,
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    private RejectionReason? ValidateAttack(int seat, Card card)
    {
        if (seat == _defender || (_table.IsEmpty && seat != _attacker))
        {
            return RejectionReason.NotYourTurn;
        }

        if (!_hands[seat].Contains(card))
        {
            return RejectionReason.CardNotInHand;
        }

        if (_table.IsEmpty)
        {
            return null;
        }

        if (!IsRankOnTable(card.Rank))
        {
            return RejectionReason.RankNotOnTable;
        }

        if (_table.Length >= AttackLimit(_defender))
        {
            return RejectionReason.AttackLimitReached;
        }

        return null;
    }

    private RejectionReason? ValidateDefend(int seat, Card attackCard, Card card)
    {
        if (seat != _defender)
        {
            return RejectionReason.NotYourTurn;
        }

        if (_phase == GamePhase.Taking)
        {
            return RejectionReason.AlreadyTaking;
        }

        if (!_hands[seat].Contains(card))
        {
            return RejectionReason.CardNotInHand;
        }

        if (UndefendedSlot(attackCard) < 0)
        {
            return RejectionReason.NoSuchAttack;
        }

        if (!card.Beats(attackCard, _trump.Suit))
        {
            return RejectionReason.DoesNotBeat;
        }

        return null;
    }

    private RejectionReason? ValidateTransfer(int seat, Card card)
    {
        if (seat != _defender)
        {
            return RejectionReason.NotYourTurn;
        }

        if (_phase == GamePhase.Taking)
        {
            return RejectionReason.AlreadyTaking;
        }

        if (_table.IsEmpty)
        {
            return RejectionReason.EmptyTable;
        }

        if (!_hands[seat].Contains(card))
        {
            return RejectionReason.CardNotInHand;
        }

        if (_table.Any(slot => slot.Defense is not null))
        {
            return RejectionReason.DefenseStarted;
        }

        if (!IsRankOnTable(card.Rank))
        {
            return RejectionReason.RankNotOnTable;
        }

        var nextDefender = NextWithCards(seat + 1);
        if (nextDefender == seat || _table.Length >= AttackLimit(nextDefender))
        {
            return RejectionReason.AttackLimitReached;
        }

        return null;
    }

    private RejectionReason? ValidateTake(int seat)
    {
        if (seat != _defender)
        {
            return RejectionReason.NotYourTurn;
        }

        if (_phase == GamePhase.Taking)
        {
            return RejectionReason.AlreadyTaking;
        }

        if (!HasUndefendedCards())
        {
            return RejectionReason.NothingToTake;
        }

        return null;
    }

    private RejectionReason? ValidateDone(int seat)
    {
        if (seat == _defender || _hands[seat].IsEmpty || _done.Contains(seat))
        {
            return RejectionReason.NotYourTurn;
        }

        if (_table.IsEmpty)
        {
            return RejectionReason.EmptyTable;
        }

        if (_phase == GamePhase.Attack && HasUndefendedCards())
        {
            return RejectionReason.UndefendedCards;
        }

        return null;
    }

    private RejectionReason? ValidateTakeBack(int seat)
    {
        var isAnswered = _playedSinceAnswer.IsEmpty || _playedSinceAnswer.Peek().Seat != seat;

        return isAnswered || _takeBacks[seat] == MaxTakeBacks ? RejectionReason.TakeBackUnavailable : null;
    }

    private void Apply(int seat, GameCommand command, List<GameEvent> events)
    {
        var player = _seats[seat];

        switch (command)
        {
            case GameCommand.Attack attack:
                PlayFromHand(seat, attack.Card);
                _table = _table.Add(new TableSlot(attack.Card, null));
                _done = [];
                events.Add(new GameEvent.CardAttacked(player, attack.Card));
                break;

            case GameCommand.Defend defend:
                PlayFromHand(seat, defend.Card);
                _table = _table.SetItem(UndefendedSlot(defend.AttackCard), new TableSlot(defend.AttackCard, defend.Card));
                _done = [];
                events.Add(new GameEvent.CardDefended(player, defend.AttackCard, defend.Card));
                break;

            case GameCommand.Transfer transfer:
                PlayFromHand(seat, transfer.Card);
                _table = _table.Add(new TableSlot(transfer.Card, null));
                _attacker = seat;
                _defender = NextWithCards(seat + 1);
                events.Add(new GameEvent.CardTransferred(player, transfer.Card));
                break;

            case GameCommand.Take:
                _phase = GamePhase.Taking;
                _done = [];
                _playedSinceAnswer = [];
                events.Add(new GameEvent.TakeDeclared(player));
                break;

            case GameCommand.Done:
                _done = _done.Add(seat);
                _playedSinceAnswer = [];
                events.Add(new GameEvent.PlayerDone(player));
                break;

            case GameCommand.TakeBack:
                _playedSinceAnswer = _playedSinceAnswer.Pop(out var played);
                _takeBacks = _takeBacks.SetItem(seat, _takeBacks[seat] + 1);
                (_hands, _table, _done, _attacker, _defender) = played.Before;
                events.Add(new GameEvent.CardTakenBack(player, played.Card));
                break;

            case GameCommand.Concede:
                _phase = GamePhase.Finished;
                _loser = player;
                events.Add(new GameEvent.PlayerConceded(player));
                events.Add(new GameEvent.GameEnded(_loser));
                break;
        }
    }

    private void FinishTrickIfSettled(List<GameEvent> events)
    {
        if (_phase == GamePhase.Attack && HasUndefendedCards())
        {
            return;
        }

        if (_table.Length < AttackLimit(_defender) && Throwers().Any(seat => !_done.Contains(seat)))
        {
            return;
        }

        var defenderTook = _phase == GamePhase.Taking;
        var cards = TableCards();

        if (defenderTook)
        {
            _hands = _hands.SetItem(_defender, _hands[_defender].AddRange(cards));
            events.Add(new GameEvent.CardsTaken(_seats[_defender], cards.Length));
        }
        else
        {
            _discarded += cards.Length;
            events.Add(new GameEvent.TrickBeaten(cards.Length));
        }

        _table = [];
        _done = [];
        _playedSinceAnswer = [];
        _firstTrick = false;
        _phase = GamePhase.Attack;

        Draw(events);

        int[] stillPlaying = [.. Enumerable.Range(0, _seats.Length).Where(seat => !_hands[seat].IsEmpty)];
        if (stillPlaying.Length <= 1)
        {
            _phase = GamePhase.Finished;
            _loser = stillPlaying.Length == 1 ? _seats[stillPlaying[0]] : null;
            events.Add(new GameEvent.GameEnded(_loser));
            return;
        }

        _attacker = NextWithCards(defenderTook ? _defender + 1 : _defender);
        _defender = NextWithCards(_attacker + 1);
        events.Add(new GameEvent.TurnChanged(_seats[_attacker], _seats[_defender]));
    }

    private void Draw(List<GameEvent> events)
    {
        for (var offset = 0; offset < _seats.Length; offset++)
        {
            var seat = (_attacker + offset) % _seats.Length;
            if (seat != _defender)
            {
                DrawUpToHandSize(seat, events);
            }
        }

        DrawUpToHandSize(_defender, events);
    }

    private void DrawUpToHandSize(int seat, List<GameEvent> events)
    {
        var count = Math.Min(HandSize - _hands[seat].Length, _deck.Length - _drawn);
        if (count <= 0)
        {
            return;
        }

        _hands = _hands.SetItem(seat, _hands[seat].AddRange(_deck.AsSpan(_drawn, count)));
        _drawn += count;
        events.Add(new GameEvent.CardsDrawn(_seats[seat], count));
    }

    private int AttackLimit(int defender)
    {
        var defended = _table.Count(slot => slot.Defense is not null);
        var defenderHandAtTrickStart = _hands[defender].Length + defended;
        var trickLimit = _firstTrick ? FirstTrickMaxAttackCards : MaxAttackCards;
        return Math.Min(trickLimit, defenderHandAtTrickStart);
    }

    private IEnumerable<int> Throwers()
    {
        return Enumerable.Range(0, _seats.Length).Where(seat => seat != _defender && !_hands[seat].IsEmpty);
    }

    private ImmutableArray<Card> TableCards()
    {
        var cards = ImmutableArray.CreateBuilder<Card>();
        foreach (var slot in _table)
        {
            cards.Add(slot.Attack);
            if (slot.Defense is { } defense)
            {
                cards.Add(defense);
            }
        }

        return cards.ToImmutable();
    }

    private bool HasUndefendedCards()
    {
        return _table.Any(slot => slot.Defense is null);
    }

    private bool IsRankOnTable(Rank rank)
    {
        return _table.Any(slot => slot.Attack.Rank == rank || slot.Defense?.Rank == rank);
    }

    private int UndefendedSlot(Card attackCard)
    {
        return _table.IndexOf(new TableSlot(attackCard, null));
    }

    private void PlayFromHand(int seat, Card card)
    {
        var isAnswer = !_playedSinceAnswer.IsEmpty && _playedSinceAnswer.Peek().Seat != seat;
        var earlier = isAnswer ? [] : _playedSinceAnswer;
        _playedSinceAnswer = earlier.Push(new PlayedCard(seat, card, new Position(_hands, _table, _done, _attacker, _defender)));
        _hands = _hands.SetItem(seat, _hands[seat].Remove(card));
    }

    private int? LowestTrumpHolder()
    {
        int? holder = null;
        var lowest = default(Rank);

        for (var seat = 0; seat < _hands.Length; seat++)
        {
            foreach (var card in _hands[seat])
            {
                if (card.Suit == _trump.Suit && (holder is null || card.Rank < lowest))
                {
                    holder = seat;
                    lowest = card.Rank;
                }
            }
        }

        return holder;
    }

    private int NextWithCards(int from)
    {
        for (var offset = 0; offset < _seats.Length; offset++)
        {
            var seat = (from + offset) % _seats.Length;
            if (!_hands[seat].IsEmpty)
            {
                return seat;
            }
        }

        throw new InvalidOperationException("No seat holds cards.");
    }

    private sealed record PlayedCard(int Seat, Card Card, Position Before);

    private sealed record Position(
        ImmutableArray<ImmutableArray<Card>> Hands,
        ImmutableArray<TableSlot> Table,
        ImmutableHashSet<int> Done,
        int Attacker,
        int Defender);
}
