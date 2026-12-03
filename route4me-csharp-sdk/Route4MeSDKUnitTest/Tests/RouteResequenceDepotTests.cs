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
    public class RouteResequenceDepotTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private DestinationResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new DestinationResponseHandler();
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

        [TestCase(false, true, true, true, TestName = "SyncCombinedChangesSetDepot")]
        [TestCase(true, true, true, true, TestName = "AsyncCombinedChangesSetDepot")]
        [TestCase(false, true, true, false, TestName = "SyncCombinedChangesClearDepot")]
        [TestCase(true, true, true, false, TestName = "AsyncCombinedChangesClearDepot")]
        [TestCase(false, true, false, false, TestName = "SyncSequenceOnlyRemainsSparse")]
        [TestCase(true, true, false, false, TestName = "AsyncSequenceOnlyRemainsSparse")]
        [TestCase(false, false, true, true, TestName = "SyncDepotOnlyRemainsSparse")]
        [TestCase(true, false, true, true, TestName = "AsyncDepotOnlyRemainsSparse")]
        [TestCase(false, false, false, false, TestName = "SyncUnchangedRouteSendsNoRequest")]
        [TestCase(true, false, false, false, TestName = "AsyncUnchangedRouteSendsNoRequest")]
        public async Task UpdateRoutePreservesChangedFields(bool asynchronous, bool changeSequence,
            bool changeDepot, bool targetDepot)
        {
            var initial = MakeRoute(1, changeDepot ? !targetDepot : targetDepot);
            var updated = MakeRoute(changeSequence ? 2 : 1, targetDepot);
            _handler.ResponseBody = "{\"route_id\":\"fixture-route\",\"addresses\":[{\"route_destination_id\":42," +
                "\"address\":\"fixture address\",\"sequence_no\":" + updated.Addresses[0].SequenceNo +
                ",\"is_depot\":" + (targetDepot ? "true" : "false") + "}]}";
            var manager = new Route4MeManager("unused");
            DataObjectRoute result;
            if (asynchronous)
            {
                var response = await manager.UpdateRouteAsync(updated, initial);
                Assert.That(response.Item2, Is.Empty);
                result = response.Item1;
            }
            else
            {
                result = manager.UpdateRoute(updated, initial, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(changeSequence || changeDepot ? 1 : 0));
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Addresses[0].SequenceNo, Is.EqualTo(updated.Addresses[0].SequenceNo));
            Assert.That(result.Addresses[0].IsDepot, Is.EqualTo(targetDepot));
            if (!changeSequence && !changeDepot) return;

            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.RouteHost));
            var body = JObject.Parse(_handler.RequestBody);
            var addresses = (JArray)body["addresses"];
            Assert.That(addresses, Has.Count.EqualTo(1));
            var address = (JObject)addresses[0];
            Assert.That((long)address["route_destination_id"], Is.EqualTo(42));
            Assert.That(address.Count, Is.EqualTo(1 + (changeSequence ? 1 : 0) + (changeDepot ? 1 : 0)));
            if (changeSequence)
                Assert.That((int)address["sequence_no"], Is.EqualTo(2));
            else
                Assert.That(address["sequence_no"], Is.Null);
            if (changeDepot)
                Assert.That((bool)address["is_depot"], Is.EqualTo(targetDepot));
            else
                Assert.That(address["is_depot"], Is.Null);
        }

        private static DataObjectRoute MakeRoute(int sequence, bool depot)
        {
            return new DataObjectRoute
            {
                RouteId = "fixture-route",
                Addresses = new[]
                {
                    new Address
                    {
                        RouteDestinationId = 42,
                        AddressString = "fixture address",
                        SequenceNo = sequence,
                        IsDepot = depot
                    }
                }
            };
        }

        private sealed class DestinationResponseHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public string RequestBody { get; private set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                RequestBody = await request.Content.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}