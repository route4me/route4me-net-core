using System;
using System.Collections;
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
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TerritoryOverloadTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private TerritoryResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new TerritoryResponseHandler();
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
                if (_previousClient != null) _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        private const string TerritoryResponse = "[{\"territory_id\":\"fixture-territory\",\"territory_name\":\"fixture name\"," +
            "\"territory_color\":\"ff0000\",\"member_id\":\"42\",\"addresses\":[11,12],\"orders\":[21]," +
            "\"territory\":{\"type\":\"circle\",\"data\":[\"40,-73\",\"100\"]}}]";

        [TestCase(false, false, TestName = "SyncTerritoryQueryReturnsFullModel")]
        [TestCase(true, false, TestName = "AsyncTerritoryQueryReturnsFullModel")]
        [TestCase(false, true, TestName = "SyncTerritoryQueryPreservesEmptyResults")]
        [TestCase(true, true, TestName = "AsyncTerritoryQueryPreservesEmptyResults")]
        public async Task TypedQueryReturnsTerritories(bool asynchronous, bool empty)
        {
            _handler.ResponseBody = empty ? "[]" : TerritoryResponse;
            var query = new TerritoryQuery { TerritoryId = "fixture-territory", Addresses = 1, Orders = 1 };
            var manager = new Route4MeManager("unused");
            TerritoryZone[] territories;
            if (asynchronous)
            {
                Tuple<TerritoryZone[], string> response = await manager.GetTerritoriesAsync(query);
                Assert.That(response.Item2, Is.Empty);
                territories = response.Item1;
            }
            else
            {
                territories = manager.GetTerritories(query, out var error);
                Assert.That(error, Is.Empty);
            }

            AssertRequest();
            var parameters = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(parameters["addresses"], Is.EqualTo("1"));
            Assert.That(parameters["orders"], Is.EqualTo("1"));
            Assert.That(territories, Has.Length.EqualTo(empty ? 0 : 1));
            if (empty) return;
            AssertFullTerritory(territories[0]);
        }

        [Test]
        public void LegacySyncQueryKeepsTerritoryZoneResult()
        {
            _handler.ResponseBody = TerritoryResponse;
            var manager = new Route4MeManager("unused");
            TerritoryZone[] territories = manager.GetTerritories(new AvoidanceZoneQuery
            {
                TerritoryId = "fixture-territory",
                DeviceID = "fixture-device"
            }, out var error);
            Assert.That(error, Is.Empty);
            AssertRequest();
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["device_id"], Is.EqualTo("fixture-device"));
            Assert.That(territories, Has.Length.EqualTo(1));
            AssertFullTerritory(territories[0]);
        }

        [Test]
        public async Task LegacyAsyncQueryKeepsAvoidanceZoneResult()
        {
            _handler.ResponseBody = TerritoryResponse;
            var manager = new Route4MeManager("unused");
            Tuple<AvoidanceZone[], string> response = await manager.GetTerritoriesAsync(new AvoidanceZoneQuery
            {
                TerritoryId = "fixture-territory",
                DeviceID = "fixture-device"
            });
            Assert.That(response.Item2, Is.Empty);
            AssertRequest();
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["device_id"], Is.EqualTo("fixture-device"));
            Assert.That(response.Item1, Has.Length.EqualTo(1));
            var territory = response.Item1[0];
            Assert.That(territory.TerritoryId, Is.EqualTo("fixture-territory"));
            Assert.That(territory.TerritoryName, Is.EqualTo("fixture name"));
            Assert.That(territory.TerritoryColor, Is.EqualTo("ff0000"));
            Assert.That(territory.MemberId, Is.EqualTo("42"));
            Assert.That(territory.Territory.Type, Is.EqualTo("circle"));
            Assert.That(territory.Territory.Data, Is.EqualTo(new[] { "40,-73", "100" }));
        }

        private static void AssertFullTerritory(TerritoryZone territory)
        {
            Assert.That(territory.TerritoryId, Is.EqualTo("fixture-territory"));
            Assert.That(territory.TerritoryName, Is.EqualTo("fixture name"));
            Assert.That(territory.TerritoryColor, Is.EqualTo("ff0000"));
            Assert.That(territory.MemberId, Is.EqualTo("42"));
            Assert.That(territory.Addresses, Is.EqualTo(new[] { 11, 12 }));
            Assert.That(territory.Orders, Is.EqualTo(new[] { 21 }));
            Assert.That(territory.Territory.Type, Is.EqualTo("circle"));
            Assert.That(territory.Territory.Data, Is.EqualTo(new[] { "40,-73", "100" }));
        }

        private void AssertRequest()
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.HasRequestContent, Is.False);
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.Territory));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["territory_id"], Is.EqualTo("fixture-territory"));
        }

        private sealed class TerritoryResponseHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public bool HasRequestContent { get; private set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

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