using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.MainMenu.Payments;
using Durak.Client.MainMenu.Shop;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using R3;
using UnityEditor;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    internal static class ShopGoods
    {
        public static readonly ShopOffer SmallPack = new("crystals_small", Currency.Money, 99, 100, null);
        public static readonly ShopOffer LargePack = new("crystals_large", Currency.Money, 1099, 1200, null);
        public static readonly ShopOffer Walnut = new("walnut", Currency.Coins, 5000, null, LookId.WalnutBack);
        public static readonly ShopOffer Frost = new("frost", Currency.Crystals, 100, null, LookId.FrostBack);
        public static readonly ShopOffer Navy = new("navy", Currency.Coins, 2000, null, LookId.NavyFelt);

        public static LookPictures Pictures() => AssetDatabase.LoadAssetAtPath<LookPictures>("Assets/_Project/Configs/UI/LookPictures.asset");

        public static ShopResponse Shop(params LookId[] owned) => new(new[] { SmallPack, LargePack, Walnut, Frost, Navy }, owned);
    }

    internal sealed class FakeShopView : IShopView
    {
        public readonly Subject<int> Packs = new();
        public readonly Subject<LookId> Looks = new();

        public string Message;
        public IReadOnlyList<PackGoods> ShownPacks;
        public IReadOnlyList<LookGoods> CardBacks;
        public IReadOnlyList<LookGoods> Felts;
        public int ScrollsToCrystals;

        public Observable<int> PackClicked => Packs;
        public Observable<LookId> LookClicked => Looks;

        public void ShowMessage(string message) => Message = message;

        public void ShowGoods(IReadOnlyList<PackGoods> packs, IReadOnlyList<LookGoods> cardBacks, IReadOnlyList<LookGoods> felts)
        {
            Message = null;
            ShownPacks = packs;
            CardBacks = cardBacks;
            Felts = felts;
        }

        public void ScrollToCrystals() => ScrollsToCrystals++;
    }

    internal sealed class FakeLookView : ILookView
    {
        public readonly Subject<Unit> Action = new();

        public (string Look, LookKind Kind, Sprite CardBack) Look;
        public Texture Felt;
        public LookAction Shown;
        public bool? Enabled;

        public Observable<Unit> ActionClicked => Action;

        public void ShowLook(string look, LookKind kind, Sprite cardBack) => Look = (look, kind, cardBack);

        public void ShowFelt(Texture feltOrNullWhileLoading) => Felt = feltOrNullWhileLoading;

        public void ShowAction(LookAction action) => Shown = action;

        public void SetActionEnabled(bool enabled) => Enabled = enabled;
    }

    internal sealed class FakePaymentStore : IPaymentStore
    {
        public readonly List<ShopOffer> AskedFor = new();
        public readonly List<StorePayment> Unfinished = new();
        public readonly List<StorePayment> Finished = new();

        private UniTaskCompletionSource<StorePayment> _answer;

        public string PriceOf(ShopOffer offer) => $"price of {offer.Id}";

        public UniTask<StorePayment> PayOrNullWhenCancelledAsync(ShopOffer offer, CancellationToken cancellation)
        {
            AskedFor.Add(offer);
            _answer = new UniTaskCompletionSource<StorePayment>();
            return _answer.Task.AttachExternalCancellation(cancellation);
        }

        public UniTask<IReadOnlyList<StorePayment>> GetUnfinishedAsync(CancellationToken cancellation) =>
            UniTask.FromResult<IReadOnlyList<StorePayment>>(Unfinished.ToArray());

        public UniTask FinishAsync(StorePayment payment, CancellationToken cancellation)
        {
            Finished.Add(payment);
            Unfinished.Remove(payment);
            return UniTask.CompletedTask;
        }

        public void Pay(StorePayment payment)
        {
            Unfinished.Add(payment);
            _answer.TrySetResult(payment);
        }

        public void Cancel() => _answer.TrySetResult(null);
    }

    internal sealed class FakePaymentView : IPaymentView
    {
        public readonly Subject<Unit> Ok = new();

        public (int Crystals, string Title, string Sum, string Message) Shown;
        public bool? Closable;

        public Observable<Unit> OkClicked => Ok;

        public void Show(int crystals, string title, string sum, string message) => Shown = (crystals, title, sum, message);

        public void SetClosable(bool closable) => Closable = closable;
    }

    internal sealed class FakeTestPaymentView : ITestPaymentView
    {
        public readonly Subject<Unit> Pay = new();
        public readonly Subject<Unit> Cancel = new();

        public (int Crystals, string Sum, string Costs, string Price) Shown;

        public Observable<Unit> PayClicked => Pay;
        public Observable<Unit> CancelClicked => Cancel;

        public void Show(int crystals, string sum, string costs, string price) => Shown = (crystals, sum, costs, price);
    }
}
