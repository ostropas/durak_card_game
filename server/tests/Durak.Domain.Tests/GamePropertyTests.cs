using Durak.Domain.Tests.Support;
using FsCheck.Xunit;

namespace Durak.Domain.Tests;

public sealed class GamePropertyTests
{
    private const int MaxAttackCards = 6;
    private const int FirstTrickMaxAttackCards = 5;

    [Property]
    public void EveryListedActionIsAccepted(int seed)
    {
        var playthrough = new Playthrough(seed);

        foreach (var move in playthrough.Moves())
        {
            Assert.True(move.Result.IsAccepted, $"{move.Command} was listed but rejected: {move.Result.Rejection}");
        }
    }

    [Property]
    public void UnlistedCommandIsRejectedAndChangesNothing(int seed)
    {
        var playthrough = new Playthrough(seed);

        foreach (var move in playthrough.Moves())
        {
            var (player, command) = playthrough.RandomCommand();
            if (playthrough.Game.GetAvailableActions(player).Contains(command))
            {
                continue;
            }

            var before = playthrough.Describe();
            var result = playthrough.Game.Execute(player, command);

            Assert.False(result.IsAccepted, $"{command} was not listed but accepted after {move.Command}");
            Assert.Empty(result.Events);
            Assert.Equal(before, playthrough.Describe());
        }
    }

    [Property]
    public void NoCardIsLostOrDuplicated(int seed)
    {
        var playthrough = new Playthrough(seed);
        AssertAllCardsAreInPlay(playthrough);

        foreach (var move in playthrough.Moves())
        {
            AssertAllCardsAreInPlay(playthrough);
        }
    }

    [Property]
    public void DefendingCardAlwaysBeatsTheAttack(int seed)
    {
        var playthrough = new Playthrough(seed);
        var trump = playthrough.Game.GetViewFor(playthrough.Seats[0]).Trump.Suit;

        foreach (var move in playthrough.Moves())
        {
            foreach (var defended in move.Result.Events.OfType<GameEvent.CardDefended>())
            {
                var sameSuitHigher = defended.Card.Suit == defended.AttackCard.Suit && defended.Card.Rank > defended.AttackCard.Rank;
                var trumpOverPlain = defended.Card.Suit == trump && defended.AttackCard.Suit != trump;

                Assert.True(sameSuitHigher || trumpOverPlain, $"{defended.Card} covered {defended.AttackCard} with trump {trump}");
            }
        }
    }

    [Property]
    public void AttackStaysWithinTheTrickLimit(int seed)
    {
        var playthrough = new Playthrough(seed);
        var firstTrick = true;
        var defenderHandAtTrickStart = DefenderHand(playthrough);

        foreach (var move in playthrough.Moves())
        {
            var view = playthrough.Game.GetViewFor(playthrough.Seats[0]);
            if (move.Command is GameCommand.Transfer or GameCommand.TakeBack)
            {
                defenderHandAtTrickStart = DefenderHand(playthrough) + view.Table.Count(slot => slot.Defense is not null);
            }

            var trickLimit = firstTrick ? FirstTrickMaxAttackCards : MaxAttackCards;

            Assert.True(view.Table.Count <= Math.Min(trickLimit, defenderHandAtTrickStart));

            if (view.Table.Count == 0 && move.Command is not GameCommand.TakeBack && view.Phase != GamePhase.Finished)
            {
                firstTrick = false;
                defenderHandAtTrickStart = DefenderHand(playthrough);
            }
        }
    }

    [Property]
    public void TransferHandsEqualUnbeatenCardsToTheNextPlayerWhoCanAnswerThemAll(int seed)
    {
        var playthrough = new Playthrough(seed);

        foreach (var move in playthrough.Moves().Where(move => move.Command is GameCommand.Transfer))
        {
            var view = playthrough.Game.GetViewFor(move.Player);

            Assert.All(view.Table, slot => Assert.Null(slot.Defense));
            Assert.Single(view.Table.Select(slot => slot.Attack.Rank).Distinct());
            Assert.Equal(move.Player, view.Attacker);
            Assert.Equal(NextHolder(view, move.Player), view.Defender);
            Assert.NotEqual(move.Player, view.Defender);
            Assert.True(DefenderHand(playthrough) >= view.Table.Count);
        }
    }

    [Property]
    public void TakeBack_ReturnsToThePositionBeforeTheCard(int seed)
    {
        var playthrough = new Playthrough(seed);
        var position = playthrough.Describe();
        var before = new Stack<(PlayerId Player, string Position)>();

        foreach (var move in playthrough.Moves())
        {
            if (move.Command is GameCommand.TakeBack)
            {
                Assert.Equal((move.Player, playthrough.Describe()), before.Pop());
            }
            else
            {
                if (before.TryPeek(out var last) && last.Player != move.Player)
                {
                    before.Clear();
                }

                before.Push((move.Player, position));
                if (move.Command is GameCommand.Take or GameCommand.Done || playthrough.Game.GetViewFor(move.Player).Table.Count == 0)
                {
                    before.Clear();
                }
            }

            position = playthrough.Describe();
        }
    }

    [Property]
    public void GameEndsWithAtMostOnePlayerHoldingCards(int seed)
    {
        var playthrough = new Playthrough(seed);

        foreach (var move in playthrough.Moves())
        {
        }

        var view = playthrough.Game.GetViewFor(playthrough.Seats[0]);
        var holders = view.Seats.Where(seat => seat.CardCount > 0).Select(seat => (PlayerId?)seat.Player).ToList();
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Equal(0, view.DeckCount);
        Assert.True(holders.Count <= 1);
        Assert.Equal(holders.SingleOrDefault(), view.Loser);
    }

    [Property]
    public void SameSeedReplaysTheSameGame(int seed)
    {
        var first = new Playthrough(seed).Moves().SelectMany(move => move.Result.Events).ToList();
        var second = new Playthrough(seed).Moves().SelectMany(move => move.Result.Events).ToList();

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
    }

    private static PlayerId NextHolder(PlayerView view, PlayerId player)
    {
        var seat = view.Seats.TakeWhile(other => other.Player != player).Count();
        return view.Seats.Skip(seat + 1).Concat(view.Seats).First(other => other.CardCount > 0).Player;
    }

    private static int DefenderHand(Playthrough playthrough)
    {
        var view = playthrough.Game.GetViewFor(playthrough.Seats[0]);
        return view.Seats.Single(seat => seat.Player == view.Defender).CardCount;
    }

    private static void AssertAllCardsAreInPlay(Playthrough playthrough)
    {
        var views = playthrough.Seats.Select(playthrough.Game.GetViewFor).ToList();
        var table = views[0].Table.SelectMany(slot => slot.Defense is { } defense ? new[] { slot.Attack, defense } : [slot.Attack]).ToList();
        var visible = views.SelectMany(view => view.Hand).Concat(table).ToList();

        Assert.Equal(visible.Count, visible.Distinct().Count());
        Assert.Equal(views[0].Seats.Sum(seat => seat.CardCount), views.Sum(view => view.Hand.Count));
        Assert.Equal(Cards.StandardDeck().Count, visible.Count + views[0].DeckCount + views[0].DiscardCount);
    }
}
