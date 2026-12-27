using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Widgets;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace Durak.Client.MainMenu.Home
{
    [DisallowMultipleComponent]
    public sealed class HomeView : MonoBehaviour, IHomeView
    {
        [SerializeField] private UiButton _quickMatch;
        [SerializeField] private TMP_Text _quickMatchCaption;
        [SerializeField] private UiButton _changeRules;
        [SerializeField] private CardFanWave _fan;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;

        public Observable<Unit> QuickMatchClicked => _quickMatch.Clicked;
        public Observable<Unit> ChangeRulesClicked => _changeRules.Clicked;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void PlayOpening()
        {
            if (!_settings.PerformanceMode.CurrentValue)
            {
                _fan.Play(_scheduler);
            }
        }

        public void ShowQuickMatch(string caption, bool available)
        {
            _quickMatchCaption.text = caption;
            _quickMatch.SetInteractable(available);
        }
    }
}
