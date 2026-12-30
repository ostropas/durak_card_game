using System;
using System.Collections.Generic;
using Durak.Client.Infrastructure.Settings;
using Durak.Contracts;
using LitMotion;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Shop
{
    [DisallowMultipleComponent]
    public sealed class ShopView : MonoBehaviour, IShopView
    {
        private const float ScrollSeconds = 0.3f;

        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private GameObject _shelves;
        [SerializeField] private RectTransform _packs;
        [SerializeField] private RectTransform _cardBacks;
        [SerializeField] private RectTransform _felts;
        [SerializeField] private PackCell _packPrefab;
        [SerializeField] private LookCell _cardBackPrefab;
        [SerializeField] private LookCell _feltPrefab;
        [SerializeField] private GameObject _messagePanel;
        [SerializeField] private TMP_Text _message;

        private readonly List<PackCell> _packCells = new();
        private readonly List<LookCell> _cardBackCells = new();
        private readonly List<LookCell> _feltCells = new();
        private readonly Subject<int> _packClicked = new();
        private readonly Subject<LookId> _lookClicked = new();
        private readonly CompositeDisposable _clicks = new();
        private IObjectResolver _resolver;
        private ISettingsModel _settings;
        private IMotionScheduler _scheduler;
        private MotionHandle _scrolling;

        public Observable<int> PackClicked => _packClicked;
        public Observable<LookId> LookClicked => _lookClicked;

        [Inject]
        public void Construct(IObjectResolver resolver, ISettingsModel settings, IMotionScheduler scheduler)
        {
            _resolver = resolver;
            _settings = settings;
            _scheduler = scheduler;
        }

        public void ShowMessage(string message)
        {
            _message.text = message;
            _messagePanel.SetActive(true);
            _shelves.SetActive(false);
        }

        public void ShowGoods(IReadOnlyList<PackGoods> packs, IReadOnlyList<LookGoods> cardBacks, IReadOnlyList<LookGoods> felts)
        {
            _messagePanel.SetActive(false);
            _shelves.SetActive(true);
            Fill(_packCells, packs, AddPack, static (cell, pack) => cell.Show(pack));
            Fill(_cardBackCells, cardBacks, _ => AddLook(_cardBackPrefab, _cardBacks), static (cell, look) => cell.Show(look));
            Fill(_feltCells, felts, _ => AddLook(_feltPrefab, _felts), static (cell, look) => cell.Show(look));
        }

        public void ScrollToCrystals()
        {
            _scrolling.TryCancel();
            _scroll.StopMovement();
            if (_settings.PerformanceMode.CurrentValue)
            {
                _scroll.verticalNormalizedPosition = 1f;
                return;
            }

            _scrolling = LMotion.Create(_scroll.verticalNormalizedPosition, 1f, ScrollSeconds)
                .WithEase(Ease.OutCubic)
                .WithScheduler(_scheduler)
                .Bind(_scroll, static (position, scroll) => scroll.verticalNormalizedPosition = position);
        }

        private static void Fill<TCell, TGoods>(List<TCell> cells, IReadOnlyList<TGoods> goods, Func<int, TCell> add, Action<TCell, TGoods> show)
            where TCell : Component
        {
            for (var i = cells.Count; i < goods.Count; i++)
            {
                cells.Add(add(i));
            }

            for (var i = 0; i < cells.Count; i++)
            {
                cells[i].gameObject.SetActive(i < goods.Count);
                if (i < goods.Count)
                {
                    show(cells[i], goods[i]);
                }
            }
        }

        // Through the container: the button of a cell gets its sound and its vibration from it.
        private PackCell AddPack(int index)
        {
            var cell = _resolver.Instantiate(_packPrefab, _packs);
            cell.Clicked
                .Subscribe((_packClicked, index), static (_, target) => target._packClicked.OnNext(target.index))
                .AddTo(_clicks);
            return cell;
        }

        private LookCell AddLook(LookCell prefab, RectTransform shelf)
        {
            var cell = _resolver.Instantiate(prefab, shelf);
            cell.Clicked
                .Subscribe(_lookClicked, static (look, clicked) => clicked.OnNext(look))
                .AddTo(_clicks);
            return cell;
        }

        private void OnDestroy()
        {
            _scrolling.TryCancel();
            _clicks.Dispose();
            _packClicked.Dispose();
            _lookClicked.Dispose();
        }
    }
}
