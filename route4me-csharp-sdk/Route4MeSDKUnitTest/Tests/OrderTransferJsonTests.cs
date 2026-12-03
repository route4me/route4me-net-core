using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderTransferJsonTests
    {
        private const string Address = "Café Avenue, Apt \"A\"";
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private TransferResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            // Public transfer methods use a fixed origin. Isolate its cached client so all
            // requests use the in-memory handler, then restore the previous client afterward.
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new TransferResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null)
                    _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [Test]
        public Task SyncTransferSendsUtf8Json()
        {
            return AssertTransferJson(false);
        }

        [Test]
        public Task AsyncTransferSendsUtf8Json()
        {
            return AssertTransferJson(true);
        }

        private async Task AssertTransferJson(bool asynchronous)
        {
            var order = new Order { OrderId = 42, RootMemberId = 123, Address1 = Address };
            var manager = new Route4MeManager("unused-source");
            Order response;
            if (asynchronous)
            {
                var result = await manager.TransferOrderToOtherPrimaryAccountAsync(order, "unused-destination");
                response = result.Item1;
                Assert.That(result.Item2, Is.Empty);
            }
            else
            {
                response = manager.TransferOrderToOtherPrimaryAccount(order, "unused-destination", out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.Order));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Charset, Is.EqualTo("utf-8"));
            var body = JObject.Parse(Encoding.UTF8.GetString(_handler.BodyBytes));
            Assert.That(body.Count, Is.EqualTo(3));
            Assert.That((long)body["order_id"], Is.EqualTo(order.OrderId));
            Assert.That((long)body["root_member_id"], Is.EqualTo(order.RootMemberId));
            Assert.That((string)body["address_1"], Is.EqualTo(order.Address1));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.OrderId, Is.EqualTo(order.OrderId));
            Assert.That(response.RootMemberId, Is.EqualTo(order.RootMemberId));
            Assert.That(response.Address1, Is.EqualTo(order.Address1));
        }

        private sealed class TransferResponseHandler : HttpMessageHandler
        {
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string MediaType { get; private set; }
            public string Charset { get; private set; }
            public byte[] BodyBytes { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                MediaType = request.Content.Headers.ContentType?.MediaType;
                Charset = request.Content.Headers.ContentType?.CharSet;
                BodyBytes = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                var responseBody = new JObject
                {
                    ["order_id"] = 42,
                    ["root_member_id"] = 123,
                    ["address_1"] = Address
                }.ToString();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(responseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}