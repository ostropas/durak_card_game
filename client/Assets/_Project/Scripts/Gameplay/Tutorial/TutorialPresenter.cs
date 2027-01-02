using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Tutorial
{
    public sealed class TutorialPresenter : IInitializable
    {
        private readonly ITutorialView _view;
        private readonly TutorialGuide _guide;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        public TutorialPresenter(ITutorialView view, TutorialGuide guide, ITexts texts, IScopeLifetime lifetime)
        {
            _view = view;
            _guide = guide;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _guide.HintOrNull
                .CombineLatest(_texts.Language, static (hint, _) => hint)
                .Subscribe(this, static (hint, presenter) => presenter.Show(hint))
                .AddTo(_lifetime);

            _view.NextClicked
                .Subscribe(_guide, static (_, guide) => guide.Next())
                .AddTo(_lifetime);
        }

        private void Show(TutorialHint hint)
        {
            if (hint == null)
            {
                _view.Hide();
                return;
            }

            var (title, body, whatToDo) = TextsOf(hint.Step);
            _view.Show(hint, _texts.Get(title), _texts.Get(body), _texts.Get(whatToDo));
        }

        private static (TextId Title, TextId Body, TextId WhatToDo) TextsOf(TutorialStep step) => step switch
        {
            TutorialStep.Goal => (TextId.TutorialGoal, TextId.TutorialGoalRule, TextId.Next),
            TutorialStep.Trump => (TextId.TutorialTrump, TextId.TutorialTrumpRule, TextId.Next),
            TutorialStep.Attack => (TextId.TutorialAttack, TextId.TutorialAttackRule, TextId.DragOntoTheTable),
            TutorialStep.ThrowIn => (TextId.TutorialThrowIn, TextId.TutorialThrowInRule, TextId.DragYoursOntoTheTable),
            TutorialStep.EndAttack => (TextId.TutorialEndAttack, TextId.TutorialEndAttackRule, TextId.TapDone),
            TutorialStep.Draw => (TextId.TutorialDraw, TextId.TutorialDrawRule, TextId.Next),
            TutorialStep.Beat => (TextId.TutorialBeat, TextId.TutorialBeatRule, TextId.DragOntoTheBotsCard),
            TutorialStep.BeatWithTrump => (TextId.TutorialBeatWithTrump, TextId.TutorialBeatWithTrumpRule, TextId.DragOntoTheNewCard),
            TutorialStep.FreePlay => (TextId.TutorialFreePlay, TextId.TutorialFreePlayRule, TextId.LetsPlay),
            TutorialStep.Transfer => (TextId.TutorialTransfer, TextId.TutorialTransferRule, TextId.DragToTheEmptyPlace),
            TutorialStep.Take => (TextId.TutorialTake, TextId.TutorialTakeRule, TextId.TapTake),
            TutorialStep.BotTakes => (TextId.TutorialBotTakes, TextId.TutorialBotTakesRule, TextId.AddACardOrTapDone),
            TutorialStep.EmptyDeck => (TextId.TutorialEmptyDeck, TextId.TutorialEmptyDeckRule, TextId.Next),
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, null)
        };
    }
}
