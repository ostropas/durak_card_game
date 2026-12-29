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
        [SerializeField] private TableCarousel _carousel;
        [SerializeField] private TablePage[] _tables;
        [SerializeField] private UiButton _play;
        [SerializeField] private TMP_Text _entry;
        [SerializeField] private GameObject _unavailable;
        [SerializeField] private TMP_Text _reason;
        [SerializeField] private TMP_Text _detail;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;

        public Observable<int> TableRequested => _carousel.Requested;
        public Observable<Unit> PlayClicked => _play.Clicked;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void ShowTable(int index, int prize, bool locked) => _tables[index].Show(prize, locked);

        public void OpenAt(int index)
        {
            _carousel.Place(index);
            if (!_settings.PerformanceMode.CurrentValue)
            {
                _tables[index].PlayOpening(_scheduler);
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

        public void ShowPlay(string entry)
        {
            _entry.text = entry;
            SetAvailable(true);
        }

        public void ShowUnavailable(string reason, string detail)
        {
            _reason.text = reason;
            _detail.text = detail;
            _detail.gameObject.SetActive(detail.Length > 0);
            SetAvailable(false);
        }

        private void SetAvailable(bool available)
        {
            _play.gameObject.SetActive(available);
            _unavailable.SetActive(!available);
        }
    }
}
