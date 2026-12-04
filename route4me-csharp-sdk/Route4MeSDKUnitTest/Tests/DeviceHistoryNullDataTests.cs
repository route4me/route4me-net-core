using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;
using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DeviceHistoryNullDataTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.DeviceLocation).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private HistoryHandler _handler;

        [SetUp]
        public void InstallInMemoryHandler()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new HistoryHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreHandler()
        {
            lock (_cacheLock)
            {
                var client = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null)
                    ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
        }

        [TestCase(false, "{}")]
        [TestCase(true, "{}")]
        [TestCase(false, "{\"data\":null}")]
        [TestCase(true, "{\"data\":null}")]
        [TestCase(false, "{\"data\":[]}")]
        [TestCase(true, "{\"data\":[]}")]
        public async Task AbsentOrEmptyHistoryUsesTheExistingNoHistoryResult(bool asynchronous, string body)
        {
            var result = await Read(asynchronous, body);
            if (asynchronous)
                Assert.That(result, Is.Null);
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Empty);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PopulatedHistoryKeepsPointsAndMetadata(bool asynchronous)
        {
            var result = await Read(asynchronous,
                "{\"data\":[{\"lt\":\"0\",\"ts\":\"123\"},{\"lt\":\"42\"}],\"mmd\":{\"summary\":{\"total_distance\":1.5}}}");
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1.Data.Length, Is.EqualTo(2));
            Assert.That(result.Item1.Data[0].TimeStamp, Is.EqualTo("123"));
            Assert.That(result.Item1.Data[1].Latitude, Is.EqualTo("42"));
            Assert.That(result.Item1.Mmd.Summary.TotalDistance, Is.EqualTo(1.5));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LiteralNullBodyKeepsTheOriginalResult(bool asynchronous)
        {
            var result = await Read(asynchronous, "null");
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Empty);
        }

        [TestCase(false, HttpStatusCode.NotFound, "{}")]
        [TestCase(true, HttpStatusCode.NotFound, "{}")]
        [TestCase(false, HttpStatusCode.OK, "{")]
        [TestCase(true, HttpStatusCode.OK, "{")]
        public async Task FailedRequestKeepsTheOriginalErrorConvention(bool asynchronous, HttpStatusCode status, string body)
        {
            _handler.Status = status;
            var result = await Read(asynchronous, body);
            if (asynchronous)
                Assert.That(result, Is.Null);
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            }
        }

        private async Task<Tuple<DeviceLocationHistoryResponse, string>> Read(bool asynchronous, string body)
        {
            _handler.Body = body;
            var manager = new Route4MeManager("fixture");
            var parameters = new GPSParameters { RouteId = "route-id" };
            if (asynchronous) return await manager.GetDeviceLocationHistoryAsync(parameters);
            var history = manager.GetDeviceLocationHistory(parameters, out var error);
            return Tuple.Create(history, error);
        }

        private sealed class HistoryHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/api/track/get_device_location.php"));
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}
