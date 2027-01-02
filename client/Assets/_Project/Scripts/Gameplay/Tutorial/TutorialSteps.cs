using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;

namespace Durak.Client.Gameplay.Tutorial
{
    public static class TutorialSteps
    {
        // Everything there is to explain about the player's turn, in the order to explain it.
        public static IEnumerable<TutorialHint> Of(MatchState state)
        {
            if (!state.IsPlayersTurn)
            {
                return Array.Empty<TutorialHint>();
            }

            var steps = state.IsDefending ? OfDefense(state) : OfAttack(state);
            return state.View.DeckCount == 0 ? steps.Prepend(new TutorialHint(TutorialStep.EmptyDeck)) : steps;
        }

        private static IEnumerable<TutorialHint> OfAttack(MatchState state)
        {
            var attack = state.AvailableActions.FirstOrDefault(static action => action.Kind == MatchActionKind.Attack);
            if (state.View.Phase == MatchPhase.Taking)
            {
                if (attack != null)
                {
                    yield return new TutorialHint(TutorialStep.BotTakes);
                }

                yield break;
            }

            if (state.View.Table.Length > 0)
            {
                yield return attack != null ? new TutorialHint(TutorialStep.ThrowIn, attack) : new TutorialHint(TutorialStep.EndAttack);
                yield break;
            }

            if (state.View.DiscardCount > 0)
            {
                yield return new TutorialHint(TutorialStep.FreePlay);
                yield break;
            }

            yield return new TutorialHint(TutorialStep.Goal);
            yield return new TutorialHint(TutorialStep.Trump);
            yield return new TutorialHint(TutorialStep.Attack, attack);
        }

        private static IEnumerable<TutorialHint> OfDefense(MatchState state)
        {
            yield return new TutorialHint(TutorialStep.Draw);

            if (state.AvailableActions.FirstOrDefault(static action => action.Kind == MatchActionKind.Transfer) is { } transfer)
            {
                yield return new TutorialHint(TutorialStep.Transfer, transfer);
            }

            var trump = state.View.Trump.Suit;
            var defenses = state.AvailableActions.Where(static action => action.Kind == MatchActionKind.Defend).ToArray();
            if (defenses.Length == 0)
            {
                yield return new TutorialHint(TutorialStep.Take);
                yield break;
            }

            var onlyTrumpsBeat = defenses.All(action => action.Card.Suit == trump && action.AttackCard.Suit != trump);
            yield return new TutorialHint(onlyTrumpsBeat ? TutorialStep.BeatWithTrump : TutorialStep.Beat, defenses[0]);
        }
    }
}
