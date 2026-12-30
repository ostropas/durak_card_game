using Durak.Client.Infrastructure.Settings;
using Durak.Client.MainMenu.Play;
using LitMotion;
using R3;
using UnityEngine;
using VContainer;

namespace Durak.Client.MainMenu.Home
{
    [DisallowMultipleComponent]
    public sealed class HomeView : MonoBehaviour, IHomeView
    {
        [SerializeField] private TableCarousel _carousel;
        [SerializeField] private PlaySlot _play;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;

        public Observable<int> TableRequested => _carousel.Requested;
        public Observable<Unit> PlayClicked => _play.PlayClicked;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void SetTableCount(int count)
        {
            _carousel.SetCount(count);
            _carousel.gameObject.SetActive(count > 0);
        }

        public void ShowTable(int index, long prize, bool locked, Sprite cardBack) => _carousel.PageOf(index).Show(prize, locked, cardBack);

        public void OpenAt(int index)
        {
            _carousel.Place(index);
            if (!_settings.PerformanceMode.CurrentValue)
            {
                _carousel.PageOf(index).PlayOpening(_scheduler);
            }
        }

        public void TurnTo(int index)
        {
            if (_settings.PerformanceMode.CurrentValue)
            {
                _carousel.Place(index);
                return;
            }

            _carousel.Glide(index, _scheduler);
        }

        public void ShowOffer(PlayOffer offer) => _play.Show(offer);
    }
}
