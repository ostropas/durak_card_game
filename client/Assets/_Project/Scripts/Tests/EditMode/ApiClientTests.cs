using System;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ApiClientTests
    {
        // The server tests hold the same text.
        private const string AgreedJson =
            "{\"tables\":[{\"id\":2,\"entry\":0,\"prize\":50,\"minRating\":null},{\"id\":5,\"entry\":5000000000,\"prize\":9000000000,\"minRating\":1100}]," +
            "\"events\":[{\"id\":12,\"theme\":3,\"table\":{\"id\":2,\"entry\":0,\"prize\":100,\"minRating\":null},\"usualPrize\":50,\"turnSeconds\":30,\"remainingSeconds\":2520}," +
            "{\"id\":9,\"theme\":2,\"table\":{\"id\":7,\"entry\":200,\"prize\":380,\"minRating\":null},\"usualPrize\":null,\"turnSeconds\":10,\"remainingSeconds\":18000}]}";

        [Test]
        public void TablesResponse_ReadsTheAgreedJson()
        {
            var response = ApiJson.Read<TablesResponse>(AgreedJson);

            Assert.That(response.Tables, Is.EqualTo(new[]
            {
                new CatalogTable(Id: 2, Entry: 0, Prize: 50, MinRating: null),
                new CatalogTable(Id: 5, Entry: 5_000_000_000, Prize: 9_000_000_000, MinRating: 1100)
            }));
            Assert.That(response.Events, Is.EqualTo(new[]
            {
                new CatalogEvent(Id: 12, EventTheme.HappyHour, new CatalogTable(Id: 2, Entry: 0, Prize: 100, MinRating: null), UsualPrize: 50, TurnSeconds: 30, RemainingSeconds: 2520),
                new CatalogEvent(Id: 9, EventTheme.Blitz, new CatalogTable(Id: 7, Entry: 200, Prize: 380, MinRating: null), UsualPrize: null, TurnSeconds: 10, RemainingSeconds: 18000)
            }));
        }

        [Test]
        public void PublicProfile_WritesTheAgreedJson() =>
            Assert.That(ApiJson.Write(new PublicProfile("Alice", AvatarId.Dancer)), Is.EqualTo("{\"nickname\":\"Alice\",\"avatar\":3}"));

        [Test]
        public void ShopResponse_ReadsTheAgreedJson()
        {
            var response = ApiJson.Read<ShopResponse>(
                "{\"offers\":[{\"id\":\"crystals_550\",\"currency\":2,\"price\":499,\"crystals\":550,\"look\":null},{\"id\":\"back_frost\",\"currency\":1,\"price\":100,\"crystals\":null,\"look\":4},{\"id\":\"felt_navy\",\"currency\":0,\"price\":5000000000,\"crystals\":null,\"look\":102}],\"ownedLooks\":[0,100,2]}");

            Assert.That(response.Offers, Is.EqualTo(new[]
            {
                new ShopOffer("crystals_550", Currency.Money, Price: 499, Crystals: 550, Look: null),
                new ShopOffer("back_frost", Currency.Crystals, Price: 100, Crystals: null, LookId.FrostBack),
                new ShopOffer("felt_navy", Currency.Coins, Price: 5_000_000_000, Crystals: null, LookId.NavyFelt)
            }));
            Assert.That(response.OwnedLooks, Is.EqualTo(new[] { LookId.EmeraldBack, LookId.GreenFelt, LookId.MidnightBack }));
        }

        [Test]
        public void ShopRequests_WriteTheAgreedJson()
        {
            var payment = new TestPayment(Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), "crystals_550", Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100"));

            Assert.That(ApiJson.Write(new ShopPurchase("back_frost")), Is.EqualTo("{\"offerId\":\"back_frost\"}"));
            Assert.That(ApiJson.Write(new ChosenLook(LookId.NavyFelt)), Is.EqualTo("{\"look\":102}"));
            Assert.That(ApiJson.Write(new StorePayment(PaymentStore.Test, "a proof")), Is.EqualTo("{\"store\":0,\"proof\":\"a proof\"}"));
            Assert.That(ApiJson.Write(payment), Is.EqualTo("{\"transactionId\":\"00112233-4455-6677-8899-aabbccddeeff\",\"offerId\":\"crystals_550\",\"playerId\":\"ffeeddcc-bbaa-9988-7766-554433221100\"}"));
        }

        [TestCase(false, "http://localhost:5211/v1/tables")]
        [TestCase(true, "https://cloud.example/v1/tables")]
        public void ApiUrl_LeadsToTheServerOfTheMatches(bool usesCloud, string expected)
        {
            var usedCloudBefore = EditorServerChoice.UsesCloud;
            var config = ScriptableObject.CreateInstance<ServerConfig>();
            try
            {
                var serialized = new SerializedObject(config);
                serialized.FindProperty("_localRealtimeUrl").stringValue = "ws://localhost:5211/v1/ws";
                serialized.FindProperty("_cloudRealtimeUrl").stringValue = "wss://cloud.example/v1/ws";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorServerChoice.UsesCloud = usesCloud;

                Assert.That(config.ApiUrl("/v1/tables").AbsoluteUri, Is.EqualTo(expected));
            }
            finally
            {
                EditorServerChoice.UsesCloud = usedCloudBefore;
                UnityEngine.Object.DestroyImmediate(config);
            }
        }
    }
}
