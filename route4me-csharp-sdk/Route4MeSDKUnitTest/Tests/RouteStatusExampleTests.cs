using System;
using System.Collections;
using System.Globalization;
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
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteStatusExampleTests
    {
        private const string RouteId = "fixture-route";
        private const string StatusBody = "{\"route_id\":\"fixture-route\",\"status\":\"started\",\"lat\":0,\"lng\":-73.5,\"planned_at\":0,\"started_at\":4102444800,\"paused_at\":null,\"completed_at\":null}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteStatusMainHost).GetLeftPart(UriPartial.Authority);
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private CultureInfo _previousCulture;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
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
            try
            {
                lock (_cacheLock)
                {
                    var testClient = _cache[_origin];
                    _cache.Remove(_origin);
                    if (_previousClient != null) _cache.Add(_origin, _previousClient);
                    Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }
                _handler.Dispose();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
                CultureInfo.CurrentCulture = _previousCulture;
                Console.SetOut(_previousOutput);
                Console.SetError(_previousError);
                _output.Dispose();
            }
        }

        [TestCase("rollback", "stream", TestName = "RollbackStream")]
        [TestCase("rollback", "connection", TestName = "RollbackConnection")]
        [TestCase("update", "stream", TestName = "UpdateStream")]
        [TestCase("update", "connection", TestName = "UpdateConnection")]
        [TestCase("planned", "stream", TestName = "PlannedStream")]
        [TestCase("planned", "connection", TestName = "PlannedConnection")]
        public void SendsSelectedOperationAndDisplaysTypedFields(string operation, string contentKind)
        {
            _handler.ContentKind = contentKind;
            SetResponse(operation);
            Assert.That(RouteStatusExample.Run(Arguments(operation)), Is.Zero);
            AssertRequest(operation);
            if (operation == "rollback") Assert.That(_handler.RequestBody, Is.Null);
            else
            {
                Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
                var payload = JObject.Parse(_handler.RequestBody);
                var expected = operation == "planned"
                    ? JObject.Parse("{\"route_ids\":[\"fixture-route\"]}")
                    : JObject.Parse("{\"status\":\"started\",\"lat\":0,\"lng\":-73.5,\"event_timestamp\":4102444800}");
                Assert.That(JToken.DeepEquals(payload, expected), Is.True);
            }
            Assert.That(_output.ToString(), Does.Contain("Route ID: fixture-route"));
            Assert.That(_output.ToString(), Does.Contain("Status: started"));
            Assert.That(_output.ToString(), Does.Contain("Latitude: 0"));
            Assert.That(_output.ToString(), Does.Contain("Longitude: -73.5"));
            Assert.That(_output.ToString(), Does.Contain("Planned at (Unix seconds): 0"));
            Assert.That(_output.ToString(), Does.Contain("Started at (Unix seconds): 4102444800"));
            Assert.That(_output.ToString(), Does.Contain("Paused at (Unix seconds): unknown"));
            Assert.That(_output.ToString(), Does.Contain("Completed at (Unix seconds): unknown"));
        }

        [TestCase("planned", TestName = "UpdatePlannedWithZeroValues")]
        [TestCase("started", TestName = "UpdateStartedWithZeroValues")]
        [TestCase("paused", TestName = "UpdatePausedWithZeroValues")]
        [TestCase("completed", TestName = "UpdateCompletedWithZeroValues")]
        public void PreservesExplicitUpdateStatusAndZeroValues(string status)
        {
            Assert.That(RouteStatusExample.Run(new[] { "route-status", "update", RouteId, status, "0", "0", "0" }), Is.Zero);
            var payload = JObject.Parse(_handler.RequestBody);
            Assert.That(payload.Count, Is.EqualTo(4));
            Assert.That((string)payload["status"], Is.EqualTo(status));
            Assert.That((double)payload["lat"], Is.Zero);
            Assert.That((double)payload["lng"], Is.Zero);
            Assert.That((long)payload["event_timestamp"], Is.Zero);
        }

        [TestCase("route.with.dots", "route.with.dots", TestName = "RawDotsRemainOneRouteId")]
        [TestCase("route name", "route%20name", TestName = "RawSpacesRemainOneRouteId")]
        [TestCase("routé", "rout%C3%A9", TestName = "RawUnicodeRemainsOneRouteId")]
        [TestCase("group/route", "group%2Froute", TestName = "RawSlashRemainsOneRouteId")]
        [TestCase("route?x=1#part", "route%3Fx%3D1%23part", TestName = "RawQueryAndFragmentRemainOneRouteId")]
        [TestCase("route%2Fname", "route%252Fname", TestName = "RawPercentEscapeIsNotDecoded")]
        public void EncodesPathIdOnce(string rawId, string encodedId)
        {
            Assert.That(RouteStatusExample.Run(new[] { "route-status", "rollback", rawId }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-status/" + encodedId + "/rollback"));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.Uri.Fragment, Is.Empty);
        }

        [Test]
        public void PlannedPreservesRawIdsInJson()
        {
            SetResponse("planned");
            var ids = new[] { "first/route?x=1#part", "routé%2Fname", "route with spaces" };
            Assert.That(RouteStatusExample.Run(new[] { "route-status", "planned", ids[0], ids[1], ids[2] }), Is.Zero);
            AssertRequest("planned");
            Assert.That(JToken.DeepEquals(JObject.Parse(_handler.RequestBody)["route_ids"], new JArray(ids)), Is.True);
            Assert.That(_output.ToString(), Does.Contain("Returned route statuses: 1"));
        }

        [TestCase("rollback", "stream", TestName = "RollbackRejectsHttpFailureStream")]
        [TestCase("update", "stream", TestName = "UpdateRejectsHttpFailureStream")]
        [TestCase("planned", "stream", TestName = "PlannedRejectsHttpFailureStream")]
        [TestCase("rollback", "connection", TestName = "RollbackRejectsHttpFailureConnection")]
        [TestCase("update", "connection", TestName = "UpdateRejectsHttpFailureConnection")]
        [TestCase("planned", "connection", TestName = "PlannedRejectsHttpFailureConnection")]
        public void HttpFailureNeverReportsSuccess(string operation, string contentKind)
        {
            SetResponse(operation);
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ContentKind = contentKind;
            Assert.That(RouteStatusExample.Run(Arguments(operation)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to complete the route status operation."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        public void UnusableResponsesFail(int scenario)
        {
            string operation = new[] { "rollback", "update", "planned" }[scenario / 4];
            _handler.Body = new[] { "null", "{}", "{", operation == "planned" ? "{\"data\":[]}" : "{\"route_id\":\"fixture-route\"}" }[scenario % 4];
            Assert.That(RouteStatusExample.Run(Arguments(operation)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to complete the route status operation."));
        }

        [Test]
        public void PlannedRejectsNullEntries()
        {
            _handler.Body = "{\"data\":[null]}";
            Assert.That(RouteStatusExample.Run(Arguments("planned")), Is.EqualTo(1));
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
        [TestCase(8)]
        [TestCase(9)]
        public void InvalidArgumentsSendNoRequest(int scenario)
        {
            var cases = new[]
            {
                new[] { "route-status" },
                new[] { "route-status", "get", RouteId },
                new[] { "route-status", "rollback", "--async" },
                new[] { "route-status", "rollback", "../other" },
                new[] { "route-status", "rollback", "." },
                new[] { "route-status", "update", RouteId },
                new[] { "route-status", "rollback", RouteId, "extra" },
                new[] { "route-status", "planned", "" },
                new[] { "route-status", "planned", RouteId, "--async" },
                new[] { "route-status", "planned" }
            };
            Assert.That(RouteStatusExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void InvalidUpdateValuesSendNoRequest(int scenario)
        {
            var args = Arguments("update");
            int[] positions = { 3, 4, 5, 4, 5, 4, 6, 6, 6 };
            string[] values = { "invented", "91", "-181", "NaN", "Infinity", "1,5", "-1", "1.5", "9223372036854775808" };
            args[positions[scenario]] = values[scenario];
            Assert.That(RouteStatusExample.Run(args), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(RouteStatusExample.Run(new[] { "route-status", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("All three commands change route state"));
        }

        [TestCase("rollback", TestName = "RollbackMissingKeySendsNoRequest")]
        [TestCase("update", TestName = "UpdateMissingKeySendsNoRequest")]
        [TestCase("planned", TestName = "PlannedMissingKeySendsNoRequest")]
        public void MissingKeySendsNoRequest(string operation)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(RouteStatusExample.Run(Arguments(operation)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private static string[] Arguments(string operation)
        {
            return operation == "update"
                ? new[] { "route-status", operation, RouteId, "started", "0", "-73.5", "4102444800" }
                : new[] { "route-status", operation, RouteId };
        }

        private void SetResponse(string operation)
        {
            _handler.Body = operation == "planned" ? "{\"data\":[" + StatusBody + "]}" : StatusBody;
        }

        private void AssertRequest(string operation)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(operation == "rollback" ? HttpMethod.Get : HttpMethod.Post));
            string suffix = operation == "planned" ? "/planned" : "/" + RouteId + (operation == "rollback" ? "/rollback" : "");
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-status" + suffix));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = StatusBody;
            public string ContentKind { get; set; } = "stream";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string RequestBody { get; private set; }
            public string MediaType { get; private set; }
            public string Authorization { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                Authorization = request.Headers.Authorization?.ToString();
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = ContentKind == "connection"
                    ? new HttpConnectionResponseContent(bytes)
                    : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the SDK's platform-content branch without a live request.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}