using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleCopyStatusTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteSchedulesIsCopy).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CopyHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new CopyHandler();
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

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task BareBooleanIsTheCopyStatus(bool asynchronous, bool copied)
        {
            _handler.Response = copied ? "true" : "false";
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Status, Is.EqualTo(copied));
            Assert.That(result.Item1.StatusCode, Is.Null);
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/scheduled-routes/is-copy/route-id"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task ExistingObjectKeepsEveryStatusField(bool asynchronous, bool copied)
        {
            _handler.Response = "{\"status\":" + (copied ? "true" : "false") + ",\"status_code\":202,\"is_success_status_code\":true}";
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Status, Is.EqualTo(copied));
            Assert.That(result.Item1.StatusCode, Is.EqualTo(202));
            Assert.That(result.Item1.IsSuccessStatusCode, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptyObjectKeepsItsHistoricalDefaults(bool asynchronous)
        {
            _handler.Response = "{}";
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Status, Is.False);
            Assert.That(result.Item1.StatusCode, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task JsonNullKeepsThePreviousEmptyResult(bool asynchronous)
        {
            _handler.Response = "null";
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Null);
        }

        [TestCase(false, " \r\ntrue\t", true)]
        [TestCase(true, " \r\ntrue\t", true)]
        [TestCase(false, "\tfalse\r\n", false)]
        [TestCase(true, "\tfalse\r\n", false)]
        public async Task WhitespaceAroundTheBooleanPreservesTheCopyState(bool asynchronous, string json, bool copied)
        {
            _handler.Response = json;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Status, Is.EqualTo(copied));
        }

        [TestCase(false, "[]")]
        [TestCase(true, "[]")]
        [TestCase(false, "\"invalid\"")]
        [TestCase(true, "\"invalid\"")]
        [TestCase(false, "{")]
        [TestCase(true, "{")]
        public async Task InvalidResponseStillReturnsAnError(bool asynchronous, string json)
        {
            _handler.Response = json;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task HttpFailureDoesNotBecomeACopyResult(bool asynchronous)
        {
            _handler.Status = HttpStatusCode.NotFound;
            _handler.Response = "true";
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        private async Task<Tuple<StatusResponse, ResultResponse>> Read(bool asynchronous)
        {
            var manager = new SchedulesManagerV5("fixture");
            if (asynchronous) return await manager.IsRouteScheduleCopiedAsync("route-id");
            var status = manager.IsRouteScheduleCopied("route-id", out var error);
            return Tuple.Create(status, error);
        }

        [Test]
        public void StandaloneStatusResponseRetainsItsObjectContract()
        {
            Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<StatusResponse>("true"));
            var original = JsonConvert.DeserializeObject<StatusResponse>("{\"status\":false,\"status_code\":200}");
            Assert.That(original.Status, Is.False);
            Assert.That(original.StatusCode, Is.EqualTo(200));
        }

        private sealed class CopyHandler : HttpMessageHandler
        {
            public string Response { get; set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Response) });
            }
        }
    }
}