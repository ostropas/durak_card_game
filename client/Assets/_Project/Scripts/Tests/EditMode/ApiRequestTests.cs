using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ApiRequestTests
    {
        private static readonly StorePayment Payment = new(PaymentStore.Test, "proof 1");

        private LoopbackServer _server;
        private ServerConfig _config;
        private FakeIdTokenSource _idTokens;
        private ApiClient _api;

        [SetUp]
        public void SetUp()
        {
            _server = new LoopbackServer();
            _config = ScriptableObject.CreateInstance<ServerConfig>();
            var serialized = new SerializedObject(_config);
            serialized.FindProperty("_localRealtimeUrl").stringValue = $"ws://{_server.Authority}/v1/ws";
            serialized.FindProperty("_cloudRealtimeUrl").stringValue = $"ws://{_server.Authority}/v1/ws";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _idTokens = new FakeIdTokenSource();
            _api = new ApiClient(_config, _idTokens);
        }

        [TearDown]
        public void TearDown()
        {
            _server.Dispose();
            Object.DestroyImmediate(_config);
        }

        [UnityTest]
        public IEnumerator TheShop_IsReadFromTheAnswer() => UniTask.ToCoroutine(async () =>
        {
            _server.AnswerBody = "{\"offers\":[],\"ownedLooks\":[102]}";
            _server.Answer(200);

            var shop = await _api.GetShopAsync(CancellationToken.None);

            Assert.That(shop.OwnedLooks, Is.EqualTo(new[] { LookId.NavyFelt }));
            Assert.That(_server.Requests, Is.EqualTo(new[] { ("GET", "/v1/shop", "Bearer token 1", string.Empty) }));
        });

        [UnityTest]
        public IEnumerator ARefusedToken_IsRefreshedAndTheSameRequestIsSentAgain() => UniTask.ToCoroutine(async () =>
        {
            _server.Answer(401, 204);

            await _api.PostPaymentAsync(Payment, CancellationToken.None);

            var body = ApiJson.Write(Payment);
            Assert.That(_server.Requests, Is.EqualTo(new[] { ("POST", "/v1/shop/payments", "Bearer token 1", body), ("POST", "/v1/shop/payments", "Bearer token 2", body) }));
            Assert.That(_idTokens.Refreshes, Is.EqualTo(new[] { false, true }));
        });

        [UnityTest]
        public IEnumerator ARefusedFreshToken_IsARefusal() => UniTask.ToCoroutine(async () =>
        {
            _server.Answer(401, 401);

            var failure = await FailureOf(_api.PostPaymentAsync(Payment, CancellationToken.None));

            Assert.That(failure, Is.InstanceOf<ApiRefusalException>());
            Assert.That(_idTokens.Refreshes, Is.EqualTo(new[] { false, true }));
        });

        [UnityTest]
        public IEnumerator ARefusal_IsNotSentAgain([Values(400, 409)] int statusCode) => UniTask.ToCoroutine(async () =>
        {
            _server.Answer(statusCode);

            var failure = await FailureOf(_api.PostPaymentAsync(Payment, CancellationToken.None));

            Assert.That(((ApiRefusalException)failure).StatusCode, Is.EqualTo(statusCode));
            Assert.That(_idTokens.Refreshes, Is.EqualTo(new[] { false }));
        });

        [UnityTest]
        public IEnumerator ABusyServer_IsNotARefusal([Values(408, 429, 503)] int statusCode) => UniTask.ToCoroutine(async () =>
        {
            _server.Answer(statusCode);

            var failure = await FailureOf(_api.PostPaymentAsync(Payment, CancellationToken.None));

            Assert.That(failure, Is.InstanceOf<UnityWebRequestException>());
            Assert.That(_server.Requests.Select(static request => request.Authorization), Is.EqualTo(new[] { "Bearer token 1" }));
        });

        private static async UniTask<Exception> FailureOf(UniTask request)
        {
            try
            {
                await request;
            }
            catch (Exception exception)
            {
                return exception;
            }

            throw new AssertionException("The request did not fail");
        }
    }
}
