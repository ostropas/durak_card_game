using MessagePack;

namespace Durak.Contracts.Tests;

public sealed class ProtocolSerializerTests
{
    // [1, 7, bin(8)] around Hello [3, "token"]. The client tests hold the same bytes.
    private const string HelloFrame = "93" + "01" + "07" + "C408" + "92" + "03" + "A5746F6B656E";

    // Neighbouring fields of one type hold different values, so a swapped key changes the bytes. The client tests hold the same bytes.
    private const string ViewBytes =
        "9B" + "02" + "91" + "920C02" + "94" + "01060504" + "91" + "92" + "920900" + "C0" + "920E01" + "07" + "08" + "03" + "00" + "01" + "C0";

    private const string ActionsBytes = "92" + "94" + "01" + "920C03" + "920900" + "00" + "94" + "05" + "C0" + "C0" + "19";
    private const string ActionsBytesWithoutPrices = "91" + "93" + "01" + "920C03" + "920900";
    private const string ClocksBytes = "91" + "93" + "01" + "CD4650" + "CD7530";
    private const string UpdateBytes = "95" + "05" + "91" + "95" + "01" + "03" + "920C00" + "920900" + "09" + ViewBytes + ActionsBytes + ClocksBytes;
    private const string SnapshotBytes = "95" + "06" + ViewBytes + ActionsBytes + ClocksBytes + "94" + "00010200";

    private static readonly MatchView View = new(
        Seat: 2,
        Hand: [new Card(Rank.Queen, Suit.Hearts)],
        CardCounts: [1, 6, 5, 4],
        Table: [new TableSlot(new Card(Rank.Nine, Suit.Clubs), null)],
        Trump: new Card(Rank.Ace, Suit.Diamonds),
        DeckCount: 7,
        DiscardCount: 8,
        Attacker: 3,
        Defender: 0,
        Phase: MatchPhase.Taking,
        Loser: null);

    private static readonly MatchAction[] Actions =
    [
        new(MatchActionKind.Defend, Card: new Card(Rank.Queen, Suit.Spades), AttackCard: new Card(Rank.Nine, Suit.Clubs)),
        new(MatchActionKind.TakeBack, Card: null, AttackCard: null, Price: 25),
    ];

    private static readonly SeatClock[] Clocks = [new(Seat: 1, RemainingMilliseconds: 18_000, TurnMilliseconds: 30_000)];

    private static readonly SeatStatus[] Statuses =
        [SeatStatus.Connected, SeatStatus.Disconnected, SeatStatus.PlayedByBot, SeatStatus.Connected];

    [Fact]
    public void MatchUpdate_MatchesTheAgreedBytes()
    {
        MatchEvent[] events =
            [new(MatchEventKind.CardDefended, Seat: 3, Card: new Card(Rank.Queen, Suit.Clubs), AttackCard: new Card(Rank.Nine, Suit.Clubs), Count: 9)];

        AssertBytes(UpdateBytes, new MatchUpdate(5, events, View, Actions, Clocks));
    }

    [Fact]
    public void MatchSnapshot_MatchesTheAgreedBytes()
    {
        AssertBytes(SnapshotBytes, new MatchSnapshot(6, View, Actions, Clocks, Statuses));
    }

    [Fact]
    public void Attack_MatchesTheAgreedBytes()
    {
        AssertBytes("92" + "07" + "920900", new Attack(7, new Card(Rank.Nine, Suit.Clubs)));
    }

    [Theory]
    [InlineData(CommandOutcome.Stale, null, "9201C0")]
    [InlineData(CommandOutcome.Rejected, RejectionReason.DoesNotBeat, "920207")]
    public void CommandReply_MatchesTheAgreedBytes(CommandOutcome outcome, RejectionReason? reason, string bytes)
    {
        var reply = new CommandReply(outcome, reason);

        Assert.Equal(bytes, Convert.ToHexString(ProtocolSerializer.Serialize(reply)));
        Assert.Equal(reply, ProtocolSerializer.Deserialize<CommandReply>(Convert.FromHexString(bytes)));
    }

    [Fact]
    public void Welcome_MatchesTheAgreedBytes()
    {
        const string player = "00112233-4455-6677-8899-aabbccddeeff";
        const string match = "ffeeddcc-bbaa-9988-7766-554433221100";
        AssertBytes("94" + GuidBytes(player) + GuidBytes(match) + "C3" + "C2", new Welcome(Guid.Parse(player), Guid.Parse(match), IsNewcomer: true));
        AssertBytes("94" + GuidBytes(player) + "C0" + "C2" + "C3", new Welcome(Guid.Parse(player), null, IsTutorialActive: true));
    }

    [Fact]
    public void Welcome_ReadsAnOlderServersMessageWithoutAMatch()
    {
        const string player = "00112233-4455-6677-8899-aabbccddeeff";

        var welcome = ProtocolSerializer.Deserialize<Welcome>(Convert.FromHexString("91" + GuidBytes(player)));

        Assert.Equal(new Welcome(Guid.Parse(player), null, IsNewcomer: false, IsTutorialActive: false), welcome);
    }

    [Fact]
    public void MatchMessages_ReadAnOlderServersBytesWithoutClocksStatusesAndPrices()
    {
        var update = ProtocolSerializer.Deserialize<MatchUpdate>(Convert.FromHexString("94" + "05" + "90" + ViewBytes + ActionsBytesWithoutPrices));
        var snapshot = ProtocolSerializer.Deserialize<MatchSnapshot>(Convert.FromHexString("93" + "06" + ViewBytes + ActionsBytesWithoutPrices));

        Assert.Equal(5, update.StateVersion);
        Assert.Null(update.Clocks);
        Assert.Equal(Actions[..1], update.AvailableActions);
        Assert.Equal(6, snapshot.StateVersion);
        Assert.Null(snapshot.Clocks);
        Assert.Null(snapshot.Statuses);
    }

    [Fact]
    public void SeatStatusChanged_MatchesTheAgreedBytes()
    {
        AssertBytes("92" + "03" + "01", new SeatStatusChanged(3, SeatStatus.Disconnected));
    }

    [Fact]
    public void QueueMessages_MatchTheAgreedBytes()
    {
        AssertBytes("92" + "05" + "C3", new QueueJoin(TableId: 5, WantsTutorial: true));
        AssertBytes("92" + "C0" + "C2", new QueueJoin(TableId: null));
        AssertBytes("90", new QueueLeave());
        AssertBytes("91" + "02", new QueueRefused(QueueRefusalReason.NotEnoughCoins));
    }

    [Fact]
    public void QueueJoin_ReadsAnOlderClientsMessageWithoutATable()
    {
        Assert.Equal(new QueueJoin(TableId: null), ProtocolSerializer.Deserialize<QueueJoin>(Convert.FromHexString("90")));
    }

    [Fact]
    public void QueueJoin_ReadsAnOlderClientsMessageAsAnOrdinarySearch()
    {
        Assert.Equal(new QueueJoin(TableId: 5, WantsTutorial: false), ProtocolSerializer.Deserialize<QueueJoin>(Convert.FromHexString("91" + "05")));
    }

    [Fact]
    public void TableReady_MatchesTheAgreedBytes()
    {
        const string id = "00112233-4455-6677-8899-aabbccddeeff";
        AssertBytes("91" + GuidBytes(id), new TableReady(Guid.Parse(id)));
    }

    [Fact]
    public void Concede_MatchesTheAgreedBytes()
    {
        const string id = "00112233-4455-6677-8899-aabbccddeeff";
        AssertBytes("91" + GuidBytes(id), new Concede(Guid.Parse(id)));
    }

    [Fact]
    public void MatchFound_MatchesTheAgreedBytes()
    {
        const string id = "00112233-4455-6677-8899-aabbccddeeff";
        AssertBytes(
            "95" + GuidBytes(id) + "92" + "92C2" + "92A5416C69636503" + "92C3C0" + "05" + "01" + "C3",
            new MatchFound(Guid.Parse(id), [new MatchSeat(IsBot: false, new PublicProfile("Alice", AvatarId.Dancer)), new MatchSeat(IsBot: true)], TableId: 5, Seat: 1, IsTutorial: true));
    }

    [Fact]
    public void MatchFound_ReadsAnOlderServersMessageWithoutATable()
    {
        const string id = "00112233-4455-6677-8899-aabbccddeeff";

        var match = ProtocolSerializer.Deserialize<MatchFound>(Convert.FromHexString("92" + GuidBytes(id) + "91" + "91C3"));

        Assert.Equal(Guid.Parse(id), match.MatchId);
        Assert.Equal([new MatchSeat(IsBot: true)], match.Seats);
        Assert.Null(match.TableId);
        Assert.False(match.IsTutorial);
    }

    [Fact]
    public void ProfileChanged_MatchesTheAgreedBytes()
    {
        AssertBytes("98" + "A5416C696365" + "CF000000012A05F200" + "CD04D2" + "07" + "03" + "CD0226" + "04" + "66",
            new ProfileChanged("Alice", 5_000_000_000, 1234, 7, AvatarId.Dancer, Crystals: 550, LookId.FrostBack, LookId.NavyFelt));
    }

    [Fact]
    public void ProfileChanged_ReadsAnOlderServersMessage()
    {
        var profile = ProtocolSerializer.Deserialize<ProfileChanged>(Convert.FromHexString("93" + "A5416C696365" + "CD03E8" + "CD04D2"));

        Assert.Equal(new ProfileChanged("Alice", 1000, 1234, 0, AvatarId.Gentleman, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt), profile);
    }

    [Fact]
    public void MatchEnded_MatchesTheAgreedBytes()
    {
        const string id = "00112233-4455-6677-8899-aabbccddeeff";
        AssertBytes("93" + GuidBytes(id) + "F0" + "32", new MatchEnded(Guid.Parse(id), RatingDelta: -16, Prize: 50));
    }

    [Fact]
    public void UpdateRequired_MatchesTheAgreedBytes()
    {
        AssertBytes("91" + "05", new UpdateRequired(5));
    }

    [Fact]
    public void Defend_MatchesTheAgreedBytes()
    {
        var defend = new Defend(7, new Card(Rank.Nine, Suit.Clubs), new Card(Rank.Queen, Suit.Spades));

        Assert.Equal("9307" + "920900" + "920C03", Convert.ToHexString(ProtocolSerializer.Serialize(defend)));
        Assert.Equal(defend, ProtocolSerializer.Deserialize<Defend>(Convert.FromHexString("9307" + "920900" + "920C03")));
    }

    [Fact]
    public void Transfer_MatchesTheAgreedBytes()
    {
        AssertBytes("92" + "07" + "920C03", new Transfer(7, new Card(Rank.Queen, Suit.Spades)));
    }

    [Fact]
    public void TakeBack_MatchesTheAgreedBytes()
    {
        AssertBytes("91" + "07", new TakeBack(7));
    }

    [Fact]
    public void Serialize_WritesTheAgreedBytes()
    {
        var hello = ProtocolSerializer.Serialize(new Hello(3, "token"));

        var frame = ProtocolSerializer.Serialize(new Envelope(MessageType.Hello, 7, hello));

        Assert.Equal(HelloFrame, Convert.ToHexString(frame));
    }

    [Fact]
    public void Deserialize_ReadsTheAgreedBytes()
    {
        var envelope = ProtocolSerializer.Deserialize<Envelope>(Convert.FromHexString(HelloFrame));

        Assert.Equal(MessageType.Hello, envelope.Type);
        Assert.Equal(7u, envelope.RequestId);
        Assert.Equal(new Hello(3, "token"), ProtocolSerializer.Deserialize<Hello>(envelope.Payload));
    }

    [Fact]
    public void Deserialize_IgnoresAFieldAppendedByANewerPeer()
    {
        var newerHello = Convert.FromHexString("93" + "03" + "A5746F6B656E" + "2A");

        Assert.Equal(new Hello(3, "token"), ProtocolSerializer.Deserialize<Hello>(newerHello));
    }

    [Theory]
    [InlineData("")]
    [InlineData("C0")]
    [InlineData("9301")]
    [InlineData("A5746F6B656E")]
    public void Deserialize_RejectsBytesThatAreNotTheMessage(string hex)
    {
        Assert.Throws<MessagePackSerializationException>(() => ProtocolSerializer.Deserialize<Envelope>(Convert.FromHexString(hex)));
    }

    [Fact]
    public void Hello_KeepsTheIdTokenOutOfItsText()
    {
        Assert.DoesNotContain("token-value", new Hello(3, "token-value").ToString(), StringComparison.Ordinal);
    }

    private static string GuidBytes(string id)
    {
        return "D924" + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(id));
    }

    private static void AssertBytes<T>(string bytes, T message)
    {
        Assert.Equal(bytes, Convert.ToHexString(ProtocolSerializer.Serialize(message)));
        Assert.Equivalent(message, ProtocolSerializer.Deserialize<T>(Convert.FromHexString(bytes)), strict: true);
    }
}
