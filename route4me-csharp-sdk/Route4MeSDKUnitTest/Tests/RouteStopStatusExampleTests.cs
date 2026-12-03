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

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteStopStatusExampleTests
    {
        private string _previousApiKey;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _origin;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _origin = new Uri(R4MEInfrastructureSettingsV5.RouteStopStatus).GetLeftPart(UriPartial.Authority);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[_origin];
                _cache.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
        }

        [TestCase(RouteStopStatus.Skipped)]
        [TestCase(RouteStopStatus.Completed)]
        [TestCase(RouteStopStatus.Failed)]
        [TestCase(RouteStopStatus.Empty)]
        public void SupportedStatusesUseExplicitDestinationIds(RouteStopStatus status)
        {
            var ids = new[] { 12L, 9007199254740993L, long.MaxValue };
            Assert.That(RouteStopStatusExample.SetStatus(ids, status), Is.True);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-stop-status"));
            Assert.That(_handler.Uri.Host, Is.EqualTo("wh.route4me.com"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.ContentType, Is.EqualTo("application/json"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(Array.FindAll(query.AllKeys, key => !string.IsNullOrEmpty(key)), Is.Empty);
            var body = JObject.Parse(_handler.RequestBody);
            Assert.That(body.Count, Is.EqualTo(2));
            Assert.That(body["destination_ids"].ToObject<long[]>(), Is.EqualTo(ids));
            Assert.That((string)body["status"], Is.EqualTo(status.ToString()));
            Assert.That(ids, Is.EqualTo(new[] { 12L, 9007199254740993L, long.MaxValue }));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void InvalidDestinationIdsAreRejectedBeforeTransport(int scenario)
        {
            var cases = new[] { null, Array.Empty<long>(), new[] { 0L }, new[] { -1L }, new[] { 1L, 0L } };
            if (scenario < 2)
                Assert.Throws<ArgumentException>(() => RouteStopStatusExample.SetStatus(cases[scenario], RouteStopStatus.Completed));
            else
                Assert.Throws<ArgumentOutOfRangeException>(() => RouteStopStatusExample.SetStatus(cases[scenario], RouteStopStatus.Completed));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void UndefinedStatusIsRejectedBeforeTransport(int status)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RouteStopStatusExample.SetStatus(new[] { 1L }, (RouteStopStatus)status));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingCredentialsAreRejectedBeforeTransport(bool whitespace)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", whitespace ? " " : null);
            Assert.Throws<InvalidOperationException>(() => RouteStopStatusExample.SetStatus(new[] { 1L }, RouteStopStatus.Completed));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HttpFailureWithSuccessShapedBodyIsNotAcknowledged(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ResponseBody = "{\"status\":true}";
            Assert.That(RouteStopStatusExample.SetStatus(new[] { 1L }, RouteStopStatus.Completed), Is.False);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void ResponseSemanticsMatchSdkAcknowledgement(int scenario)
        {
            var bodies = new[] { "{\"status\":false}", "{\"status\":false}", "", "null", "{}", "invalid-json", "", "{}" };
            _handler.ResponseBody = bodies[scenario];
            _handler.ConnectionContent = scenario == 1 || scenario == 2 || scenario == 7;
            if (scenario == 2 || scenario == 6) _handler.Status = HttpStatusCode.NoContent;
            bool expectedAcknowledgement = scenario == 1 || scenario == 2 || scenario == 7;
            Assert.That(RouteStopStatusExample.SetStatus(new[] { 1L }, RouteStopStatus.Completed), Is.EqualTo(expectedAcknowledgement));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{\"status\":true}";
            public bool ConnectionContent { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }
            public string ContentType { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                ContentType = request.Content?.Headers.ContentType?.MediaType;
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(ResponseBody);
                HttpContent content = ConnectionContent
                    ? new HttpConnectionResponseContent(bytes)
                    : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the SDK's platform-content branch without a live connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}