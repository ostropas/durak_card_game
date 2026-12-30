using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Core.Timing;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Tables;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Events
{
    public sealed class EventsPresenter : IInitializable
    {
        private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

        private readonly List<string> _timesLeft = new();
        private readonly IEventsView _view;
        private readonly TableCatalog _catalog;
        private readonly EventLooks _looks;
        private readonly TableAccess _access;
        private readonly MainMenuNavigation _navigation;
        private readonly OpponentSearch _search;
        private readonly TimeProvider _time;
        private readonly ITexts _texts;
        private readonly IScopeLifetime _lifetime;

        private IReadOnlyList<RunningEvent> _events;

        public EventsPresenter(
            IEventsView view,
            TableCatalog catalog,
            EventLooks looks,
            TableAccess access,
            MainMenuNavigation navigation,
            OpponentSearch search,
            TimeProvider time,
            ITexts texts,
            IScopeLifetime lifetime)
        {
            _view = view;
            _catalog = catalog;
            _looks = looks;
            _access = access;
            _navigation = navigation;
            _search = search;
            _time = time;
            _texts = texts;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _catalog.EventsByEnd
                .CombineLatest(_access.Changed, static (events, _) => events)
                .Subscribe(this, static (events, presenter) => presenter.Show(events))
                .AddTo(_lifetime);

            _navigation.CurrentTab
                .CombineLatest(_catalog.EventsByEnd, static (tab, events) => tab == MainMenuTab.Events && events.Count > 0)
                .SubscribeAwait(
                    async (isCounting, cancellation) =>
                    {
                        if (isCounting)
                        {
                            await CountDownAsync(cancellation);
                        }
                    },
                    AwaitOperation.Switch)
                .AddTo(_lifetime);

            _navigation.CurrentTab
                .Where(static tab => tab == MainMenuTab.Events)
                .Subscribe(_catalog, static (_, catalog) => catalog.Reload())
                .AddTo(_lifetime);

            _view.PlayClicked
                .Subscribe(this, static (index, presenter) => presenter._search.Start(presenter._events[index].Details.Table.Id))
                .AddTo(_lifetime);
        }

        private void Show(IReadOnlyList<RunningEvent> events)
        {
            _events = events;
            if (events.Count == 0)
            {
                _view.ShowMessage(_access.ReasonAgainstEveryTableOrNull() ?? _texts.Get(TextId.NoEvents));
                return;
            }

            _view.SetEventCount(events.Count);
            for (var i = 0; i < events.Count; i++)
            {
                Show(i, events[i].Details);
            }

            ShowTimesLeft();
        }

        private void Show(int index, CatalogEvent details)
        {
            var look = _looks.Get(details.Theme);
            _view.ShowEvent(index, look.Picture, _texts.Get(look.Name), Hint(details), details.Table.Prize);
            _view.ShowOffer(index, _access.OfferAt(details.Table));
        }

        private string Hint(CatalogEvent details) => details.UsualPrize is { } usualPrize
            ? _texts.Get(TextId.UsualPrize, AmountFormat.Grouped(usualPrize))
            : _texts.Get(TextId.TurnSeconds, details.TurnSeconds);

        private async UniTask CountDownAsync(CancellationToken cancellation)
        {
            while (true)
            {
                ShowTimesLeft();
                await _time.DelayAsync(ToTheNextSecond(), cancellation);
            }
        }

        // Every event of one answer passes its whole seconds at the same moments. Waiting for the next one,
        // not for a second, keeps the late frame of each tick from adding up to a skipped second.
        private TimeSpan ToTheNextSecond()
        {
            var fraction = TimeSpan.FromTicks(_events[0].TimeLeft(_time).Ticks % TimeSpan.TicksPerSecond);
            return fraction > TimeSpan.Zero ? fraction : Second;
        }

        private void ShowTimesLeft()
        {
            for (var i = 0; i < _events.Count; i++)
            {
                if (i == _timesLeft.Count)
                {
                    _timesLeft.Add(string.Empty);
                }

                var timeLeft = Text(_events[i].TimeLeft(_time));
                if (timeLeft != _timesLeft[i])
                {
                    _timesLeft[i] = timeLeft;
                    _view.ShowTimeLeft(i, timeLeft);
                }
            }
        }

        private string Text(TimeSpan timeLeft)
        {
            var left = RoundedUpToSeconds(timeLeft);
            if (left.Days > 0)
            {
                return _texts.Get(TextId.DaysLeft, left.Days, left.Hours);
            }

            return left.Hours > 0
                ? _texts.Get(TextId.HoursLeft, left.Hours, left.Minutes)
                : _texts.Get(TextId.TimeLeft, $"{left.Minutes}:{left.Seconds:00}");
        }

        private static TimeSpan RoundedUpToSeconds(TimeSpan time) => TimeSpan.FromSeconds(Math.Ceiling(time.TotalSeconds));
    }
}
