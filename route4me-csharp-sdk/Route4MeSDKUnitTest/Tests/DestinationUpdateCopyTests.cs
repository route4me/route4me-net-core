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
    public class DestinationUpdateCopyTests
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

        [Test]
        public Task SyncRouteDestinationCopiesAddressProperties()
        {
            return AssertDestinationCopy(false, false);
        }

        [Test]
        public Task AsyncRouteDestinationCopiesAddressProperties()
        {
            return AssertDestinationCopy(true, false);
        }

        [Test]
        public Task SyncOptimizationDestinationCopiesAddressProperties()
        {
            return AssertDestinationCopy(false, true);
        }

        [Test]
        public Task AsyncOptimizationDestinationCopiesAddressProperties()
        {
            return AssertDestinationCopy(true, true);
        }

        private async Task AssertDestinationCopy(bool asynchronous, bool optimization)
        {
            const string addressJson = "{\"route_destination_id\":42,\"address\":\"updated destination\",\"alias\":\"returned alias\"}";
            _handler.ResponseBody = optimization
                ? "{\"addresses\":[{\"route_destination_id\":7}," + addressJson + "]}"
                : addressJson;
            var input = new Address
            {
                RouteId = "fixture-route",
                OptimizationProblemId = "fixture-optimization",
                RouteDestinationId = 42,
                AddressString = "A & B, café",
                Alias = "copied alias",
                Latitude = 40.5,
                Longitude = -73.25,
                SequenceNo = 3,
                IsDepot = false
            };
            var manager = new Route4MeManager("unused");
            Address destination;
            if (asynchronous)
            {
                var response = optimization
                    ? await manager.UpdateOptimizationDestinationAsync(input)
                    : await manager.UpdateRouteDestinationAsync(input);
                Assert.That(response.Item2, Is.Empty);
                destination = response.Item1;
            }
            else
            {
                string error;
                destination = optimization
                    ? manager.UpdateOptimizationDestination(input, out error)
                    : manager.UpdateRouteDestination(input, out error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(optimization
                ? "/api.v4/optimization_problem.php"
                : "/api.v4/address.php"));
            var body = JObject.Parse(_handler.RequestBody);
            Assert.That((string)body["address"], Is.EqualTo(input.AddressString));
            Assert.That((string)body["alias"], Is.EqualTo(input.Alias));
            Assert.That((double)body["lat"], Is.EqualTo(input.Latitude));
            Assert.That((double)body["lng"], Is.EqualTo(input.Longitude));
            Assert.That((int)body["sequence_no"], Is.EqualTo(input.SequenceNo));
            Assert.That((bool)body["is_depot"], Is.False);
            Assert.That(destination, Is.Not.Null);
            Assert.That(destination.RouteDestinationId, Is.EqualTo(42));
            Assert.That(destination.AddressString, Is.EqualTo("updated destination"));
            Assert.That(destination.Alias, Is.EqualTo("returned alias"));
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