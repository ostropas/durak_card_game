using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Tables;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TableCatalogTests
    {
        private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);
        private static readonly CatalogTable First = new(Id: 2, Entry: 0, Prize: 50, MinRating: null);
        private static readonly CatalogTable Second = new(Id: 5, Entry: 200, Prize: 350, MinRating: 1100);

        private FakeApiClient _api;
        private FakeConnectionStatus _connection;
        private FakeTimeProvider _time;
        private RecordingLogHandler _log;
        private ScopeLifetime _lifetime;
        private TableCatalog _catalog;
        private List<IReadOnlyList<CatalogTable>> _published;

        [SetUp]
        public void SetUp()
        {
            _api = new FakeApiClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connecting);
            _time = new FakeTimeProvider();
            _log = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
            _catalog = new TableCatalog(_api, _connection, TestRetries.On(_time), _time, new Logger(_log), _lifetime);
            _published = new List<IReadOnlyList<CatalogTable>>();
            _catalog.Tables.Skip(1).Subscribe(_published.Add).AddTo(_lifetime);
            _catalog.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _catalog.Dispose();
        }

        [Test]
        public void EveryConnection_LoadsTheTables()
        {
            _catalog.Reload();
            Assert.That(_api.Requests, Is.Zero, "There is no server to ask yet");

            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(First);
            Assert.That(_catalog.Tables.CurrentValue, Is.EqualTo(new[] { First }));

            _connection.Value.Value = ConnectionStatus.Retrying;
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(First, Second);

            Assert.That(_api.Requests, Is.EqualTo(2));
            Assert.That(_catalog.Tables.CurrentValue, Is.EqualTo(new[] { First, Second }));
        }

        [Test]
        public void FailedLoad_IsRepeatedAfterTheDelayAndKeepsTheLastTables()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(First);
            _catalog.Reload();

            _api.Fail();

            Assert.That(_catalog.IsFailing.CurrentValue, Is.True);
            Assert.That(_catalog.Tables.CurrentValue, Is.EqualTo(new[] { First }));
            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            _time.Advance(TestRetries.FirstPause - Moment);
            Assert.That(_api.Requests, Is.EqualTo(2));
            _time.Advance(Moment);
            Assert.That(_api.Requests, Is.EqualTo(3));

            _api.Answer(Second);

            Assert.That(_catalog.IsFailing.CurrentValue, Is.False);
            Assert.That(_catalog.Tables.CurrentValue, Is.EqualTo(new[] { Second }));
        }

        [Test]
        public void LostConnection_StopsTheRetries()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Fail();

            _connection.Value.Value = ConnectionStatus.Retrying;
            _time.Advance(TestRetries.FirstPause);

            Assert.That(_api.Requests, Is.EqualTo(1));
        }

        [Test]
        public void SameTablesAgain_AreNotPublished()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(First, Second);
            _catalog.Reload();

            _api.Answer(First, Second);
            Assert.That(_published, Has.Count.EqualTo(1));

            _catalog.Reload();
            _api.Answer(Second);
            Assert.That(_published, Has.Count.EqualTo(2));
        }

        [Test]
        public void AnEvent_CountsDownFromTheAnswer()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _time.Advance(TimeSpan.FromSeconds(10));
            var running = Event(id: 12, remainingSeconds: 2520);

            _api.Answer(Both, running);

            var published = _catalog.EventsByEnd.CurrentValue.Single();
            Assert.That(published.Details, Is.EqualTo(running));
            Assert.That(published.TimeLeft(_time), Is.EqualTo(TimeSpan.FromSeconds(2520)));

            _time.Advance(TimeSpan.FromSeconds(20.5));

            Assert.That(published.TimeLeft(_time), Is.EqualTo(TimeSpan.FromSeconds(2499.5)));
        }

        [Test]
        public void TheEndOfTheFirstEvent_LoadsTheTablesAgain()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(Both, Event(id: 12, remainingSeconds: 90), Event(id: 9, remainingSeconds: 3600));

            _time.Advance(TimeSpan.FromSeconds(90) - Moment);
            Assert.That(_api.Requests, Is.EqualTo(1));
            _time.Advance(Moment);

            Assert.That(_api.Requests, Is.EqualTo(2));
            Assert.That(Published(), Is.EqualTo(new[] { 12, 9 }), "The last events stay while the next ones load");
            Assert.That(_catalog.EventsByEnd.CurrentValue[0].TimeLeft(_time), Is.EqualTo(TimeSpan.Zero));

            _time.Advance(TimeSpan.FromSeconds(2));
            _api.Answer(Both, Event(id: 9, remainingSeconds: 3508));

            Assert.That(Published(), Is.EqualTo(new[] { 9 }));
            _time.Advance(TimeSpan.FromSeconds(3508) - Moment);
            Assert.That(_api.Requests, Is.EqualTo(2));
            _time.Advance(Moment);
            Assert.That(_api.Requests, Is.EqualTo(3));

            _api.Answer(Both);

            Assert.That(Published(), Is.Empty);
            _time.Advance(TimeSpan.FromDays(1));
            Assert.That(_api.Requests, Is.EqualTo(3), "No event is left to wait for");
        }

        [Test]
        public void FailedLoadAtTheEndOfAnEvent_IsRepeated()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(Both, Event(id: 12, remainingSeconds: 30));
            _time.Advance(TimeSpan.FromSeconds(30));

            _api.Fail();
            _time.Advance(TestRetries.FirstPause);

            Assert.That(_api.Requests, Is.EqualTo(3));
        }

        [Test]
        public void AnEventThatEndsWithoutAConnection_WaitsForTheNextOne()
        {
            _connection.Value.Value = ConnectionStatus.Connected;
            _api.Answer(Both, Event(id: 12, remainingSeconds: 30));

            _connection.Value.Value = ConnectionStatus.Retrying;
            _time.Advance(TimeSpan.FromSeconds(30));
            Assert.That(_api.Requests, Is.EqualTo(1));

            _connection.Value.Value = ConnectionStatus.Connected;
            Assert.That(_api.Requests, Is.EqualTo(2));
        }

        private static CatalogTable[] Both => new[] { First, Second };

        private int[] Published() => _catalog.EventsByEnd.CurrentValue.Select(running => running.Details.Id).ToArray();

        private static CatalogEvent Event(int id, int remainingSeconds) =>
            new(id, EventTheme.HappyHour, First, UsualPrize: 25, TurnSeconds: 30, remainingSeconds);
    }
}
