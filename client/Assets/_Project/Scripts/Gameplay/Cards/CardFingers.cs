using System;
using System.Collections.Generic;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    public sealed class CardFingers : IDisposable
    {
        private const float LongestTapSlip = 24f;

        private readonly Dictionary<int, PressedCard> _pressed = new();
        private readonly Subject<Card> _tapped = new();
        private readonly Subject<Card> _pickedUp = new();
        private readonly Subject<Card> _putBack = new();
        private readonly Subject<(CardView View, SwipeReach Reach)> _dropped = new();
        private CardSwipe _swipe;

        public Observable<Card> Tapped => _tapped;
        public Observable<Card> PickedUp => _pickedUp;
        public Observable<Card> PutBack => _putBack;
        public Observable<(CardView View, SwipeReach Reach)> Dropped => _dropped;

        public CardView Carried => _swipe?.Card;

        public void Press(int finger, CardView view, Vector2 at)
        {
            TakeAway(finger);
            _pressed[finger] = new PressedCard(view, view.Card, at);
        }

        public void Move(int finger, Vector2 to, float now)
        {
            if (_pressed.TryGetValue(finger, out var pressed) && Vector2.Distance(pressed.At, to) >= LongestTapSlip)
            {
                _pressed.Remove(finger);
                PickUp(finger, pressed, now);
            }

            if (IsCarrying(finger))
            {
                _swipe.Follow(to);
            }
        }

        public void Release(int finger, Vector2 at, float now)
        {
            Move(finger, at, now);
            if (_pressed.Remove(finger, out var pressed) && pressed.StillShowsItsCard)
            {
                _tapped.OnNext(pressed.Card);
            }

            if (!IsCarrying(finger))
            {
                return;
            }

            var reach = _swipe.Reach(at, now);
            if (reach == SwipeReach.Hand)
            {
                PutCarriedBack();
                return;
            }

            var dropped = _swipe.Card;
            _swipe = null;
            _dropped.OnNext((dropped, reach));
        }

        public void TakeAway(int finger)
        {
            _pressed.Remove(finger);
            if (IsCarrying(finger))
            {
                PutCarriedBack();
            }
        }

        public void TakeAllAway()
        {
            _pressed.Clear();
            PutCarriedBack();
        }

        public void Forget(CardView view)
        {
            if (view == Carried)
            {
                _swipe = null;
            }
        }

        public void Dispose()
        {
            _tapped.Dispose();
            _pickedUp.Dispose();
            _putBack.Dispose();
            _dropped.Dispose();
        }

        private void PickUp(int finger, PressedCard pressed, float now)
        {
            if (!pressed.StillShowsItsCard)
            {
                return;
            }

            // The input module can lose a finger without a word, so the card of the one before may still be up.
            PutCarriedBack();
            _swipe = new CardSwipe(pressed.View, finger, pressed.At, now);
            pressed.View.PickUp();
            _pickedUp.OnNext(pressed.Card);
        }

        private bool IsCarrying(int finger) => _swipe != null && _swipe.FingerId == finger;

        private void PutCarriedBack()
        {
            if (_swipe == null)
            {
                return;
            }

            var card = _swipe.Card.Card;
            _swipe = null;
            _putBack.OnNext(card);
        }

        private readonly struct PressedCard
        {
            public PressedCard(CardView view, Card card, Vector2 at)
            {
                View = view;
                Card = card;
                At = at;
            }

            public CardView View { get; }
            public Card Card { get; }
            public Vector2 At { get; }

            public bool StillShowsItsCard => View.IsInHand && View.Card == Card;
        }
    }
}
