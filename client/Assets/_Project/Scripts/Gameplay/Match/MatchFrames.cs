using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Match
{
    public static class MatchFrames
    {
        public static readonly TimeSpan Flight = TimeSpan.FromSeconds(0.3);
        public static readonly TimeSpan LastLook = Flight + TimeSpan.FromSeconds(0.5);
        public static readonly TimeSpan DealStep = TimeSpan.FromSeconds(0.09);

        public static TimeSpan Deal(MatchView view) => DealTurnOfOwnCard(view.CardCounts.Max() - 1) + Flight;

        public static TimeSpan DealTurnOfOpponentCard(int index) => DealStep * (index * 2);

        public static TimeSpan DealTurnOfOwnCard(int index) => DealStep * (index * 2 + 1);

        public static IReadOnlyList<MatchFrame> Between(MatchState previous, MatchState next)
        {
            var frames = new List<MatchFrame>();
            var view = previous.View;
            var played = false;
            var lastMotion = MatchMotion.Move;
            foreach (var step in next.EventsSincePrevious)
            {
                switch (step.Kind)
                {
                    case MatchEventKind.CardAttacked:
                        view = Play(view, step, view.Table.Append(new TableSlot(step.Card, null)));
                        played = true;
                        break;
                    case MatchEventKind.CardDefended:
                        view = Play(view, step, view.Table.Select(slot => slot.Attack == step.AttackCard ? new TableSlot(slot.Attack, step.Card) : slot));
                        played = true;
                        break;
                    case MatchEventKind.TrickBeaten:
                        AddPlayedCard();
                        view = view with { Table = Array.Empty<TableSlot>(), DiscardCount = view.DiscardCount + step.Count };
                        frames.Add(new MatchFrame(next.UnplayableStep(view), MatchMotion.Beaten, LastLook));
                        break;
                    case MatchEventKind.CardsTaken:
                        AddPlayedCard();
                        view = Take(view, step);
                        frames.Add(new MatchFrame(next.UnplayableStep(view), MatchMotion.Taken, LastLook));
                        break;
                    case MatchEventKind.CardTakenBack:
                        lastMotion = MatchMotion.Taken;
                        break;
                }
            }

            frames.Add(new MatchFrame(next, lastMotion, Flight));
            return frames;

            void AddPlayedCard()
            {
                if (played)
                {
                    frames.Add(new MatchFrame(next.UnplayableStep(view), MatchMotion.Move, Flight));
                }
            }
        }

        private static MatchView Play(MatchView view, MatchEvent step, IEnumerable<TableSlot> table) => view with
        {
            Table = table.ToArray(),
            Hand = view.Hand.Where(card => card != step.Card).ToArray(),
            CardCounts = Add(view.CardCounts, step.Seat, -1)
        };

        private static MatchView Take(MatchView view, MatchEvent step)
        {
            var taken = view.Table.SelectMany(slot => new[] { slot.Attack, slot.Defense }).Where(card => card != null);
            return view with
            {
                Table = Array.Empty<TableSlot>(),
                Hand = step.Seat == view.Seat ? view.Hand.Concat(taken).ToArray() : view.Hand,
                CardCounts = Add(view.CardCounts, step.Seat, step.Count)
            };
        }

        private static int[] Add(int[] counts, int? seat, int change) =>
            counts.Select((count, index) => index == seat ? count + change : count).ToArray();
    }
}
