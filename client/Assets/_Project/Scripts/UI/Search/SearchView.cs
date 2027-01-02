using Durak.Client.Infrastructure.Settings;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using LitMotion;
using LitMotion.Extensions;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace Durak.Client.UI.Search
{
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public sealed class SearchView : MonoBehaviour, ISearchView
    {
        private const float FadeSeconds = 0.2f;
        private const float TurnSeconds = 1.4f;
        private const float PopSeconds = 0.3f;
        private const float PopFromScale = 0.6f;

        [SerializeField] private CanvasGroup _group;
        [SerializeField] private AvatarView _playerAvatar;
        [SerializeField] private GameObject _looking;
        [SerializeField] private RectTransform _spinner;
        [SerializeField] private RectTransform _opponent;
        [SerializeField] private AvatarView _opponentAvatar;
        [SerializeField] private TMP_Text _opponentName;
        [SerializeField] private UiButton _cancel;
        [SerializeField] private GameObject _pair;
        [SerializeField] private GameObject _refusal;
        [SerializeField] private TMP_Text _refusalReason;
        [SerializeField] private UiButton _leave;
        [SerializeField] private TMP_Text _leaveLabel;

        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _fade;
        private MotionHandle _spin;
        private MotionHandle _pop;

        public Observable<Unit> CancelClicked => Observable.Merge(_cancel.Clicked, _leave.Clicked);

        private bool IsAnimated => !_settings.PerformanceMode.CurrentValue;

        [Inject]
        public void Construct(ISettingsModel settings, IMotionScheduler scheduler)
        {
            _settings = settings;
            _scheduler = scheduler;
        }

        public void SetPlayer(AvatarId avatar) => _playerAvatar.Show(avatar);

        public void Hide()
        {
            StopMotion();
            _group.blocksRaycasts = false;
            if (!gameObject.activeSelf || !IsAnimated)
            {
                gameObject.SetActive(false);
                return;
            }

            _fade = LMotion.Create(_group.alpha, 0f, FadeSeconds)
                .WithEase(Ease.OutQuad)
                .WithScheduler(_scheduler)
                .Bind(this, static (alpha, view) => view.FadeOut(alpha));
        }

        private void FadeOut(float alpha)
        {
            _group.alpha = alpha;
            if (alpha <= 0f)
            {
                gameObject.SetActive(false);
            }
        }

        public void ShowLooking(bool canCancel)
        {
            StopMotion();
            _pair.SetActive(true);
            _refusal.SetActive(false);
            _looking.SetActive(true);
            _opponent.gameObject.SetActive(false);
            _cancel.gameObject.SetActive(canCancel);
            _group.blocksRaycasts = true;
            gameObject.SetActive(true);
            if (!IsAnimated)
            {
                _group.alpha = 1f;
                return;
            }

            _fade = LMotion.Create(_group.alpha, 1f, FadeSeconds).WithEase(Ease.OutQuad).WithScheduler(_scheduler).BindToAlpha(_group);
            _spin = LMotion.Create(0f, -360f, TurnSeconds)
                .WithLoops(-1)
                .WithScheduler(_scheduler)
                .BindToLocalEulerAnglesZ(_spinner);
        }

        public void ShowOpponent(string opponentName, AvatarId? avatarOrNullForBot)
        {
            StopMotion();
            _opponentName.text = opponentName;
            _opponentAvatar.Show(avatarOrNullForBot);
            _looking.SetActive(false);
            _opponent.gameObject.SetActive(true);
            _opponent.localScale = Vector3.one;
            _cancel.gameObject.SetActive(false);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            gameObject.SetActive(true);
            if (IsAnimated)
            {
                _pop = LMotion.Create(Vector3.one * PopFromScale, Vector3.one, PopSeconds)
                    .WithEase(Ease.OutBack)
                    .WithScheduler(_scheduler)
                    .BindToLocalScale(_opponent);
            }
        }

        public void ShowRefusal(string reason, string leave)
        {
            StopMotion();
            _refusalReason.text = reason;
            _leaveLabel.text = leave;
            _pair.SetActive(false);
            _refusal.SetActive(true);
            _cancel.gameObject.SetActive(false);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            gameObject.SetActive(true);
        }

        private void StopMotion()
        {
            _fade.TryCancel();
            _spin.TryCancel();
            _pop.TryCancel();
        }

        private void OnDestroy() => StopMotion();

        private void Reset() => _group = GetComponent<CanvasGroup>();
    }
}
