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
                Object.DestroyImmediate(config);
            }
        }
    }
}
