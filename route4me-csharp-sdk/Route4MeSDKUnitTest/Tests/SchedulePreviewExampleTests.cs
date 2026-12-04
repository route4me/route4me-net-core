using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class SchedulePreviewExampleTests
    {
        private const string RouteId = "private-route.v1";
        private const string Success = "{\"version\":\"private-version\",\"dates\":[{\"date\":\"2026-01-01\",\"scheduled\":true,\"created\":true,\"excluded\":false},{\"date\":\"2026-01-02\",\"scheduled\":false,\"created\":false,\"excluded\":true},{\"date\":\"2026-01-03\",\"scheduled\":true,\"created\":false,\"excluded\":false}]}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteSchedules).GetLeftPart(UriPartial.Authority);
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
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
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReadsPreviewWithoutPrivateOutput(bool asynchronous)
        {
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.Zero);
            AssertRequest(RouteId);
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Preview entries: 3", "Scheduled entries: 2", "Created entries: 1", "Excluded entries: 1")));
            AssertNoPrivateOutput();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyPreviewIsZero(bool asynchronous)
        {
            _handler.Json = "{\"dates\":[]}";
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.Zero);
            AssertRequest(RouteId);
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Preview entries: 0", "Scheduled entries: 0", "Created entries: 0", "Excluded entries: 0")));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public void MissingPreviewIsNotReportedAsZero(int shape, bool asynchronous)
        {
            _handler.Json = new[] { "{}", "{\"dates\":null}", "{\"dates\":[null]}", "null" }[shape];
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public void RejectedResponsesDoNotBecomePreviewResults(int scenario, bool asynchronous)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.ConnectionContent = scenario % 2 != 0;
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        public void MalformedResponsesUseGenericFailure(int shape, bool asynchronous)
        {
            _handler.Json = shape == 0 ? "{private-diagnostic" : "{\"dates\":1}";
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RawRouteIdentifierIsEncodedOnce(bool asynchronous)
        {
            const string raw = "route.v1 /?#+%東京";
            var args = Arguments(asynchronous);
            args[1] = raw;
            Assert.That(SchedulePreviewExample.Run(args), Is.Zero);
            AssertRequest(raw);
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            AssertNoPrivateOutput();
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
        public void InvalidArgumentsSendNoRequests(int scenario)
        {
            var arguments = new[]
            {
                Array.Empty<string>(),
                new[] { "schedule-preview" },
                new[] { "other", RouteId, "2026-01-01", "2026-01-03" },
                new[] { "schedule-preview", " ", "2026-01-01", "2026-01-03" },
                new[] { "schedule-preview", "--async", "2026-01-01", "2026-01-03" },
                new[] { "schedule-preview", ".", "2026-01-01", "2026-01-03" },
                new[] { "schedule-preview", "..", "2026-01-01", "2026-01-03" },
                new[] { "schedule-preview", RouteId, "2026-02-29", "2026-03-01" },
                new[] { "schedule-preview", RouteId, "2026-01-03", "2026-01-01" },
                new[] { "schedule-preview", RouteId, "01/01/2026", "2026-01-03" },
                new[] { "schedule-preview", RouteId, "2026-01-01", "2026-01-03", "--unknown" },
                new[] { "schedule-preview", RouteId, "2026-01-01", "2026-01-03", "--async", "extra" }
            };
            Assert.That(SchedulePreviewExample.Run(arguments[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            AssertNoPrivateOutput();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingCredentialsSendNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(SchedulePreviewExample.Run(Arguments(asynchronous)), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            AssertNoPrivateOutput();
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(SchedulePreviewExample.Run(new[] { "schedule-preview", "--help" }), Is.Zero);
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("--async"));
            AssertNoPrivateOutput();
        }

        private static string[] Arguments(bool asynchronous)
        {
            return asynchronous
                ? new[] { "schedule-preview", RouteId, "2026-01-01", "2026-01-03", "--async" }
                : new[] { "schedule-preview", RouteId, "2026-01-01", "2026-01-03" };
        }

        private static string Lines(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        private void AssertRequest(string rawRouteId)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/route-schedules/" + Uri.EscapeDataString(rawRouteId) + "/preview"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.HasContent, Is.False);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["start"], Is.EqualTo("2026-01-01"));
            Assert.That(query["end"], Is.EqualTo("2026-01-03"));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(query.AllKeys.Count(key => !string.IsNullOrEmpty(key)), Is.EqualTo(2));
        }

        private void AssertGenericFailure()
        {
            Assert.That(_output.ToString(), Is.EqualTo(Lines("The schedule preview could not be read.")));
            AssertNoPrivateOutput();
        }

        private void AssertNoPrivateOutput()
        {
            foreach (var value in new[] { "unused", "private-", "2026-01-01", "2026-01-03", "route4me.com", "東京" })
                Assert.That(_output.ToString(), Does.Not.Contain(value));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = Success;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool ConnectionContent { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasContent = request.Content != null;
                byte[] bytes = Encoding.UTF8.GetBytes(Json);
                HttpContent content = ConnectionContent ? new HttpConnectionResponseContent(bytes) : new StreamContent(new MemoryStream(bytes));
                return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
            }
        }

        // A named in-memory stand-in for the platform content branch; it opens no connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}