using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Result;
using Durak.Client.Gameplay.Table;
using Durak.Client.Gameplay.TurnTimer;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using R3;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeRealtimeClient : IRealtimeClient
    {
        public readonly List<(MessageType Type, object Message)> Sent = new();

        public uint LastRequestId;

        private readonly Subject<Envelope> _received = new();
        private uint _issuedRequestId;

        public Observable<Envelope> Received => _received;

        public uint NextRequestId() => ++_issuedRequestId;

        public void SendIfConnected<T>(MessageType type, T message, uint requestId = 0)
        {
            Sent.Add((type, message));
            LastRequestId = requestId;
        }

        public void Receive<T>(MessageType type, T message, uint requestId = 0) =>
            _received.OnNext(new Envelope(type, requestId, ProtocolSerializer.Serialize(message)));
    }

    internal sealed class FakeMatch : IMatchModel, IMatchService
    {
        public readonly ReactiveProperty<MatchState> Value = new();
        public readonly ReactiveProperty<SeatStatus> Status = new();
        public readonly ReactiveProperty<bool> Found = new();
        public readonly ReactiveProperty<MatchEnded> Ended = new();
        public readonly Subject<Unit> Refusals = new();
        public readonly List<MatchAction> Played = new();
        public readonly ReactiveProperty<IReadOnlyList<Card>> BeingPlayed = new(Array.Empty<Card>());
        public readonly ReactiveProperty<NextMatchSearchState> Search = new(new NextMatchSearchState(NextMatchStage.NotSearching));
        public int SearchesForTheNextMatch;
        public int Concessions;
        public int LeavesBeforeTheDeal;

        public ReadOnlyReactiveProperty<MatchState> State => Value;
        public ReadOnlyReactiveProperty<IReadOnlyList<Card>> CardsBeingPlayed => BeingPlayed;
        public ReadOnlyReactiveProperty<SeatStatus> OpponentStatus => Status;
        public ReadOnlyReactiveProperty<bool> IsMatchFound => Found;
        public ReadOnlyReactiveProperty<NextMatchSearchState> NextMatchSearch => Search;
        public ReadOnlyReactiveProperty<MatchEnded> Reward => Ended;
        public Observable<Unit> TakeBackRefused => Refusals;

        public void PlayAgain() => SearchesForTheNextMatch++;

        public void Play(MatchAction action) => Played.Add(action);

        public void Concede() => Concessions++;

        public void LeaveBeforeTheDeal() => LeavesBeforeTheDeal++;
    }

    internal sealed class FakeLeaveMatchView : ILeaveMatchView
    {
        public readonly Subject<Unit> Leave = new();
        public readonly Subject<Unit> Stay = new();

        public Observable<Unit> LeaveClicked => Leave;
        public Observable<Unit> StayClicked => Stay;
    }

    internal sealed class FakeHandView : IHandView
    {
        public readonly Subject<Card> Taps = new();
        public IReadOnlyList<HandCard> Shown;
        public MatchMotion Motion;
        private readonly Subject<Card> _pickUps = new();
        private readonly Subject<Card> _putBacks = new();
        private readonly Subject<CardDrop> _drops = new();
        private Card _held;

        public Observable<Card> CardTapped => Taps;
        public Observable<Card> CardPickedUp => _pickUps;
        public Observable<Card> CardPutBack => _putBacks;
        public Observable<CardDrop> CardDropped => _drops;

        public void PickUp(Card card)
        {
            _held = card;
            _pickUps.OnNext(card);
        }

        public void PutBack()
        {
            var card = _held;
            _held = null;
            _putBacks.OnNext(card);
        }

        public void Drop(Card card, Card ontoOrNull = null) => LetGo(new CardDrop(card, ontoOrNull, isOverTable: true));

        public void Flick(Card card) => LetGo(new CardDrop(card, null, isOverTable: false));

        public void Show(IReadOnlyList<HandCard> cards, MatchMotion motion) => (Shown, Motion) = (cards, motion);

        public void TakeFromFingers()
        {
            if (_held != null)
            {
                PutBack();
            }
        }

        private void LetGo(CardDrop drop)
        {
            if (_held != drop.Card)
            {
                PickUp(drop.Card);
            }

            _held = null;
            _drops.OnNext(drop);
        }
    }

    internal sealed class FakeTableView : ITableView
    {
        public IReadOnlyList<TableCard> Shown;
        public TransferOffer? Transfer;
        public MatchMotion Motion;

        public void Show(IReadOnlyList<TableCard> cards, TransferOffer? transfer, MatchMotion motion) =>
            (Shown, Transfer, Motion) = (cards, transfer, motion);
    }

    internal sealed class FakeActionBarView : IActionBarView
    {
        public readonly Subject<Unit> Clicks = new();
        public AvatarId? Avatar;
        public string Status;
        public string Action;
        public readonly Subject<Unit> TakeBackClicks = new();
        public string TakeBack;

        public Observable<Unit> ActionClicked => Clicks;
        public Observable<Unit> TakeBackClicked => TakeBackClicks;

        public void SetAvatar(AvatarId avatar) => Avatar = avatar;

        public void ShowStatus(string status) => Status = status;

        public void ShowAction(string label) => Action = label;

        public void HideAction() => Action = null;

        public void ShowTakeBack(string label) => TakeBack = label;

        public void HideTakeBack() => TakeBack = null;
    }

    internal sealed class FakeTutorialView : ITutorialView
    {
        public readonly Subject<Unit> Next = new();
        public TutorialHint Hint;
        public string Text;

        public Observable<Unit> NextClicked => Next;

        public void Show(TutorialHint hint, string title, string body, string whatToDo) =>
            (Hint, Text) = (hint, $"{title}: {body} [{whatToDo}]");

        public void Hide() => (Hint, Text) = (null, null);
    }

    internal sealed class FakeTurnTimerView : ITurnTimerView
    {
        public bool? IsPlayersTurn;
        public float Left;

        public void Show(bool isPlayersTurn) => IsPlayersTurn = isPlayersTurn;

        public void SetLeft(float share) => Left = share;

        public void Hide() => IsPlayersTurn = null;
    }

    internal sealed class FakeResultView : IResultView
    {
        public readonly Subject<Unit> PlayAgain = new();
        public readonly Subject<Unit> MainMenu = new();
        public string Shown = "nothing yet";
        public string Reward = "nothing yet";

        public Observable<Unit> PlayAgainClicked => PlayAgain;
        public Observable<Unit> MainMenuClicked => MainMenu;

        public void Show(string title, string details) => Shown = $"{title}: {details}";

        public void ShowReward(string reward) => Reward = reward;

        public void Hide() => Shown = null;
    }

    internal sealed class FakeSoundBank : ISoundBank
    {
        private readonly UniTaskCompletionSource _load = new();

        public SoundGroup? Loaded { get; private set; }

        public async UniTask<IDisposable> LoadAsync(SoundGroup group, CancellationToken cancellation)
        {
            await _load.Task.AttachExternalCancellation(cancellation);
            Loaded = group;
            return Disposable.Create(this, static bank => bank.Loaded = null);
        }

        public void Complete() => _load.TrySetResult();

        public void Fail(string reason) => _load.TrySetException(new InvalidOperationException(reason));
    }

    internal static class Matches
    {
        public static Card SixOfClubs => new(Rank.Six, Suit.Clubs);
        public static Card TenOfClubs => new(Rank.Ten, Suit.Clubs);
        public static Card SevenOfDiamonds => new(Rank.Seven, Suit.Diamonds);
        public static Card EightOfClubs => new(Rank.Eight, Suit.Clubs);
        public static Card EightOfDiamonds => new(Rank.Eight, Suit.Diamonds);
        public static Card EightOfHearts => new(Rank.Eight, Suit.Hearts);
        public static Card SixOfDiamonds => new(Rank.Six, Suit.Diamonds);
        public static Card TenOfDiamonds => new(Rank.Ten, Suit.Diamonds);
        public static Card NineOfSpades => new(Rank.Nine, Suit.Spades);

        // The player sits at seat 1 and diamonds are trumps.
        public static MatchState State(
            Card[] hand = null,
            TableSlot[] table = null,
            MatchAction[] actions = null,
            bool defending = false,
            MatchPhase phase = MatchPhase.Attack,
            int? loser = null,
            int version = 7,
            SeatClock clock = null,
            bool againstBot = false,
            int deck = 12,
            int discard = 4,
            params MatchEvent[] events) =>
            new(version, events, View(hand, table, defending, phase, loser, deck, discard), actions ?? Array.Empty<MatchAction>(), clock, Seats(againstBot)[0]);

        public static MatchSeat[] Seats(bool againstBot, int seat = 1)
        {
            var player = new MatchSeat(IsBot: false, new PublicProfile("Alice", AvatarId.Dancer));
            var opponent = againstBot ? new MatchSeat(IsBot: true) : new MatchSeat(IsBot: false, new PublicProfile("Bob", AvatarId.Captain));
            return seat == 0 ? new[] { player, opponent } : new[] { opponent, player };
        }

        public static MatchView View(
            Card[] hand = null,
            TableSlot[] table = null,
            bool defending = false,
            MatchPhase phase = MatchPhase.Attack,
            int? loser = null,
            int deck = 12,
            int discard = 4) =>
            new(
                1,
                hand ?? Array.Empty<Card>(),
                new[] { 5, hand?.Length ?? 0 },
                table ?? Array.Empty<TableSlot>(),
                new Card(Rank.Nine, Suit.Diamonds),
                deck,
                discard,
                defending ? 0 : 1,
                defending ? 1 : 0,
                phase,
                loser);

        public static TableSlot[] Table(params Card[] attacks) => attacks.Select(card => new TableSlot(card, null)).ToArray();

        public static MatchEvent Attacked(int seat, Card card) => new(MatchEventKind.CardAttacked, seat, card, null, 0);

        public static MatchEvent Transferred(int seat, Card card) => new(MatchEventKind.CardTransferred, seat, card, null, 0);

        public static MatchEvent TakenBack(int seat, Card card) => new(MatchEventKind.CardTakenBack, seat, card, null, 0);

        public static MatchEvent Defended(int seat, Card card, Card attack) => new(MatchEventKind.CardDefended, seat, card, attack, 0);

        public static MatchEvent Beaten(int count) => new(MatchEventKind.TrickBeaten, null, null, null, count);

        public static MatchEvent Conceded(int seat) => new(MatchEventKind.Conceded, seat, null, null, 0);

        public static MatchEvent Taken(int seat, int count) => new(MatchEventKind.CardsTaken, seat, null, null, count);

        public static MatchAction Attack(Card card) => new(MatchActionKind.Attack, card, null);

        public static MatchAction Defend(Card card, Card attack) => new(MatchActionKind.Defend, card, attack);

        public static MatchAction Transfer(Card card) => new(MatchActionKind.Transfer, card, null);

        public static MatchAction Take() => new(MatchActionKind.Take, null, null);

        public static MatchAction Done() => new(MatchActionKind.Done, null, null);

        public static MatchAction TakeBack(long price) => new(MatchActionKind.TakeBack, null, null, price);
    }
}
