using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteStatusReadTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteStatusMainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private ReadHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new ReadHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        private const string RouteId = "0123456789ABCDEF0123456789ABCDEF";

        [TestCase(false)]
        [TestCase(true)]
        public async Task CurrentStatusReadsTheSelectedRoute(bool asynchronous)
        {
            var manager = new RouteStatusManagerV5("fixture");
            _handler.Json = "{\"route_id\":\"" + RouteId + "\",\"status\":\"started\",\"started_at\":0}";
            if (asynchronous)
            {
                var current = await manager.GetRouteStatusAsync(RouteId);
                Assert.That(current.Item2, Is.Null);
                Assert.That(current.Item1.Status, Is.EqualTo("started"));
                Assert.That(current.Item1.StartedAt, Is.Zero);
            }
            else
            {
                var current = manager.GetRouteStatus(RouteId, out var error);
                Assert.That(error, Is.Null);
                Assert.That(current.Status, Is.EqualTo("started"));
                Assert.That(current.StartedAt, Is.Zero);
            }
            AssertGet("/modules/api/v5.0/route-status/" + RouteId);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task HistoryPreservesFiltersAndEmptyResults(bool asynchronous, bool empty)
        {
            var manager = new RouteStatusManagerV5("fixture");
            var query = new RouteStatusHistoryParameters { RouteId = RouteId, Start = 100, End = 200, OrderBy = "asc" };
            _handler.Json = empty ? "{\"data\":[]}" : "{\"data\":[{\"route_id\":\"" + RouteId + "\",\"status\":\"paused\"}]}";
            RouteStatusHistoryResponse history;
            if (asynchronous)
            {
                var result = await manager.GetRouteStatusHistoryAsync(query);
                Assert.That(result.Item2, Is.Null);
                history = result.Item1;
            }
            else
            {
                history = manager.GetRouteStatusHistory(query, out var error);
                Assert.That(error, Is.Null);
            }
            AssertGet("/modules/api/v5.0/route-status/" + RouteId + "/history");
            var fields = System.Web.HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(fields["order_by"], Is.EqualTo("asc"));
            Assert.That(fields["start"], Is.EqualTo("100"));
            Assert.That(fields["end"], Is.EqualTo("200"));
            Assert.That(history.Data, Has.Length.EqualTo(empty ? 0 : 1));
            if (!empty)
            {
                Assert.That(history.Data[0].Status, Is.EqualTo("paused"));
                Assert.That(history.Data[0].RouteId, Is.EqualTo(RouteId));
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task HttpErrorsDoNotBecomeStatusResults(bool asynchronous, bool readHistory)
        {
            var manager = new RouteStatusManagerV5("fixture");
            _handler.StatusCode = HttpStatusCode.BadRequest;
            _handler.Json = "{\"status\":\"started\",\"data\":[]}";
            var query = new RouteStatusHistoryParameters { RouteId = RouteId, Start = 100, End = 200 };
            if (readHistory && asynchronous)
            {
                var result = await manager.GetRouteStatusHistoryAsync(query);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else if (readHistory)
            {
                Assert.That(manager.GetRouteStatusHistory(query, out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            else if (asynchronous)
            {
                var result = await manager.GetRouteStatusAsync(RouteId);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(manager.GetRouteStatus(RouteId, out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            Assert.That(_handler.Requests, Is.EqualTo(1));
        }

        private void AssertGet(string path)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path));
        }

        private sealed class ReadHandler : HttpMessageHandler
        {
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
            public string Json { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(StatusCode)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}