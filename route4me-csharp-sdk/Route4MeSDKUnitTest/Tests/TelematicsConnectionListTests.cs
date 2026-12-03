using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TelematicsConnectionListTests
    {
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private ConnectionResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new ConnectionResponseHandler();
            lock (_cacheLock)
            {
                // Isolate both the correct origin and the former vendor origin so regressions
                // cannot escape the in-memory handler through a previously cached client.
                _previousClients.Clear();
                foreach (var origin in new[]
                {
                    R4MEInfrastructureSettings.MainHost,
                    new Uri(R4MEInfrastructureSettings.TelematicsVendorsHost).GetLeftPart(UriPartial.Authority)
                })
                {
                    _previousClients.Add(origin, _cachedClients[origin]);
                    _cachedClients.Remove(origin);
                }

                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var previous in _previousClients)
                {
                    var testClient = _cachedClients[previous.Key];
                    _cachedClients.Remove(previous.Key);
                    if (previous.Value != null) _cachedClients.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }

                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [Test]
        public Task SyncConnectionListUsesConnectionEndpoint()
        {
            return AssertConnections(false, false);
        }

        [Test]
        public Task AsyncConnectionListUsesConnectionEndpoint()
        {
            return AssertConnections(true, false);
        }

        [Test]
        public Task SyncEmptyConnectionListRemainsEmpty()
        {
            return AssertConnections(false, true);
        }

        [Test]
        public Task AsyncEmptyConnectionListRemainsEmpty()
        {
            return AssertConnections(true, true);
        }

        private async Task AssertConnections(bool asynchronous, bool empty)
        {
            _handler.ResponseBody = empty ? "[]" : "[{\"id\":42,\"vendor_id\":9,\"name\":\"fixture connection\"}]";
            var parameters = new TelematicsVendorParameters { ApiToken = "unused-token", VendorID = 9, Page = 2 };
            var manager = new Route4MeManager("unused");
            TelematicsConnection[] connections;
            if (asynchronous)
            {
                var response = await manager.GetTelematicsConnectionsAsync(parameters);
                Assert.That(response.Item2, Is.Empty);
                connections = response.Item1;
            }
            else
            {
                connections = manager.GetTelematicsConnections(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.TelematicsConnection));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_token"], Is.EqualTo("unused-token"));
            Assert.That(query["vendor_id"], Is.EqualTo("9"));
            Assert.That(query["page"], Is.EqualTo("2"));
            Assert.That(_handler.HasRequestContent, Is.False);
            Assert.That(connections, Is.Not.Null);
            Assert.That(connections, Has.Length.EqualTo(empty ? 0 : 1));
            if (!empty)
            {
                Assert.That(connections[0].Id, Is.EqualTo(42));
                Assert.That(connections[0].VendorId, Is.EqualTo(9));
                Assert.That(connections[0].Name, Is.EqualTo("fixture connection"));
            }
        }

        private sealed class ConnectionResponseHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasRequestContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasRequestContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody))),
                    RequestMessage = request
                });
            }
        }
    }
}