using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Events;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Profile;
using Durak.Client.MainMenu.Return;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Tutorial;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using Object = UnityEngine.Object;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeProfileModel : IProfileModel
    {
        public readonly ReactiveProperty<PlayerProfile> Value;

        public FakeProfileModel(PlayerProfile start) => Value = new ReactiveProperty<PlayerProfile>(start);

        public ReadOnlyReactiveProperty<PlayerProfile> Profile => Value;
    }

    internal sealed class FakeProfileStore : IProfileStore
    {
        public readonly List<ProfileChanged> Saved = new();
        public bool IsCleared;

        private readonly ProfileChanged _stored;

        public FakeProfileStore(ProfileChanged stored) => _stored = stored;

        public ProfileChanged Load() => _stored;

        public void Save(ProfileChanged profile) => Saved.Add(profile);

        public void Clear() => IsCleared = true;
    }

    internal sealed class FakeWalletModel : IWalletModel
    {
        public readonly ReactiveProperty<long> Value;

        public FakeWalletModel(long start) => Value = new ReactiveProperty<long>(start);

        public readonly ReactiveProperty<long> CrystalsValue = new();

        public ReadOnlyReactiveProperty<long> Coins => Value;
        public ReadOnlyReactiveProperty<long> Crystals => CrystalsValue;
    }

    internal sealed class FakePlayerHeaderView : IPlayerHeaderView
    {
        public readonly Subject<Unit> Clicks = new();
        public string Name;
        public AvatarId? Avatar;
        public int Rating = -1;

        public Observable<Unit> Clicked => Clicks;

        public void SetName(string playerName) => Name = playerName;

        public void SetAvatar(AvatarId avatar) => Avatar = avatar;

        public void SetRating(int rating) => Rating = rating;
    }

    internal sealed class FakeHeaderView : IHeaderView
    {
        public readonly FakePlayerHeaderView PlayerView = new();
        public readonly Subject<Unit> Settings = new();

        public IPlayerHeaderView Player => PlayerView;
        public Observable<Unit> SettingsClicked => Settings;
    }

    internal sealed class FakeCurrencyPillView : ICurrencyPillView
    {
        public readonly Subject<Unit> Add = new();
        public long Amount = -1;

        public Observable<Unit> AddClicked => Add;

        public void SetAmount(long amount) => Amount = amount;
    }

    internal sealed class FakeWalletView : IWalletView
    {
        public readonly FakeCurrencyPillView GoldView = new();
        public readonly FakeCurrencyPillView CrystalsView = new();

        public ICurrencyPillView Gold => GoldView;
        public ICurrencyPillView Crystals => CrystalsView;
    }

    internal sealed class FakeTabBarView : ITabBarView
    {
        public readonly Subject<int> Clicks = new();
        public int Selected = -1;

        public Observable<int> TabClicked => Clicks;

        public void Select(int index) => Selected = index;

        public void SetBadge(int index, int count)
        {
        }
    }

    internal sealed class FakeContentView : IContentView
    {
        public readonly List<string> Shown = new();

        public void ShowEvents() => Shown.Add("Events");

        public void ShowHome() => Shown.Add("Home");

        public void ShowShop() => Shown.Add("Shop");
    }

    internal sealed class FakeHomeView : IHomeView
    {
        public readonly Subject<int> Requests = new();
        public readonly Subject<Unit> Play = new();
        public readonly Dictionary<int, (long Prize, bool Locked)> Tables = new();
        public readonly List<int> TurnedTo = new();
        public readonly Dictionary<int, Sprite> CardBacks = new();

        public Observable<int> TableRequested => Requests;
        public Observable<Unit> PlayClicked => Play;

        public int TableCount = -1;
        public int OpenedAt = -1;
        public PlayOffer Offer;

        public bool Available => Offer.IsAvailable;
        public string Entry => Offer.Entry;
        public string Reason => Offer.Reason;
        public string Detail => Offer.Detail;

        public void SetTableCount(int count) => TableCount = count;

        public void ShowTable(int index, long prize, bool locked, Sprite cardBack)
        {
            Tables[index] = (prize, locked);
            CardBacks[index] = cardBack;
        }

        public void OpenAt(int index) => OpenedAt = index;

        public void TurnTo(int index) => TurnedTo.Add(index);

        public void ShowOffer(PlayOffer offer) => Offer = offer;
    }

    internal sealed class FakeEventsView : IEventsView
    {
        public readonly Subject<int> Play = new();
        public readonly Dictionary<int, (GameObject Picture, string Title, string Hint, long Prize)> Events = new();
        public readonly Dictionary<int, PlayOffer> Offers = new();
        public readonly Dictionary<int, string> TimesLeft = new();

        public int EventCount = -1;
        public int LabelChanges;
        public string Message;

        public Observable<int> PlayClicked => Play;

        public void SetEventCount(int count)
        {
            EventCount = count;
            Message = null;
        }

        public void ShowEvent(int index, GameObject picture, string title, string hint, long prize) =>
            Events[index] = (picture, title, hint, prize);

        public void ShowOffer(int index, PlayOffer offer) => Offers[index] = offer;

        public void ShowTimeLeft(int index, string timeLeft)
        {
            LabelChanges++;
            TimesLeft[index] = timeLeft;
        }

        public void ShowMessage(string message)
        {
            EventCount = 0;
            Message = message;
        }
    }

    internal sealed class FakeSearchView : ISearchView
    {
        public readonly Subject<Unit> Cancel = new();
        public readonly List<string> Shown = new();
        public AvatarId? Player;
        public AvatarId? Opponent;

        public Observable<Unit> CancelClicked => Cancel;

        public void SetPlayer(AvatarId avatar) => Player = avatar;

        public void Hide() => Shown.Add("hidden");

        public void ShowLooking(bool canCancel) => Shown.Add(canCancel ? "looking" : "looking without a cancel");

        public void ShowOpponent(string opponentName, AvatarId? avatarOrNullForBot)
        {
            Shown.Add(opponentName);
            Opponent = avatarOrNullForBot;
        }

        public void ShowRefusal(string reason, string leave) => Shown.Add($"{reason} [{leave}]");
    }

    internal sealed class FakeTutorialInviteView : ITutorialInviteView
    {
        public readonly Subject<Unit> Skip = new();
        public bool? IsShown;

        public Observable<Unit> SkipClicked => Skip;

        public void Show() => IsShown = true;

        public void Hide() => IsShown = false;
    }

    internal sealed class FakeProfileView : IProfileView
    {
        public readonly Subject<string> Typed = new();
        public readonly Subject<AvatarId> Avatars = new();
        public readonly Subject<Unit> Save = new();
        public readonly Subject<Unit> Cheats = new();
        public string Name;
        public AvatarId? Selected;
        public bool? SaveEnabled;
        public bool? Failed;
        public bool? CheatsShown;

        public Observable<string> NameChanged => Typed;
        public Observable<AvatarId> AvatarClicked => Avatars;
        public Observable<Unit> SaveClicked => Save;
        public Observable<Unit> CheatsClicked => Cheats;

        public void SetName(string playerName) => Name = playerName;

        public void SelectAvatar(AvatarId avatar) => Selected = avatar;

        public void SetSaveEnabled(bool enabled) => SaveEnabled = enabled;

        public void SetFailed(bool failed) => Failed = failed;

        public void SetCheatsShown(bool shown) => CheatsShown = shown;
    }

    internal sealed class RecordingLogHandler : ILogHandler
    {
        public readonly List<string> Messages = new();

        public void LogFormat(LogType logType, Object context, string format, params object[] args) =>
            Messages.Add(string.Format(format, args));

        public void LogException(System.Exception exception, Object context) => Messages.Add(exception.Message);
    }

    internal sealed class FakeSceneNavigation : ISceneNavigation
    {
        public readonly List<string> Opened = new();

        public void OpenMainMenu() => Opened.Add("MainMenu");

        public void OpenGameplay() => Opened.Add("Gameplay");
    }

    internal sealed class FakeReturnToMatchView : IReturnToMatchView
    {
        public readonly Subject<Unit> Return = new();
        public readonly Subject<Unit> Leave = new();

        public bool? LeaveEnabled;

        public Observable<Unit> ReturnClicked => Return;
        public Observable<Unit> LeaveClicked => Leave;

        public void SetLeaveEnabled(bool enabled) => LeaveEnabled = enabled;
    }

    internal sealed class FakeWindowService : IWindowService
    {
        public readonly List<Type> Opened = new();
        public readonly List<Type> Closed = new();
        public Exception Failure;

        public UniTask OpenAsync<TPresenter>(CancellationToken cancellation) where TPresenter : IWindowPresenter
        {
            Opened.Add(typeof(TPresenter));
            return Failure == null ? UniTask.CompletedTask : UniTask.FromException(Failure);
        }

        public void Close<TPresenter>() where TPresenter : IWindowPresenter => Closed.Add(typeof(TPresenter));
    }
}
