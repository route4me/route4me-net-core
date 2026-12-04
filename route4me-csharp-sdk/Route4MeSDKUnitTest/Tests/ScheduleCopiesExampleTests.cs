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

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleCopiesExampleTests
    {
        private const string RouteId = "private-route.v1";
        private const string ScheduleId = "private-schedule.v1";
        private const string Date = "2026-01-01";
        private const string Success = "{\"parent_route_id\":\"private-parent\",\"scheduled_routes\":[{\"schedule_uid\":\"private-schedule\",\"child_route_id\":\"private-child-one\",\"route_date\":\"2026-01-01\"},{\"schedule_uid\":\"private-schedule\",\"child_route_id\":\"private-child-two\",\"route_date\":\"2026-01-02\"},{}]}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteSchedulesCopies).GetLeftPart(UriPartial.Authority);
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
        public void ReadsCopiesWithoutPrivateOutput(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.Zero);
            AssertRequest(RouteId, ScheduleId, Date);
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Scheduled copies returned: 3", "Copies with route identifiers: 2")));
            AssertNoPrivateOutput();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyCopiesHaveZeroCounts(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            _handler.Json = "{\"scheduled_routes\":[]}";
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.Zero);
            AssertRequest(RouteId, ScheduleId, Date);
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Scheduled copies returned: 0", "Copies with route identifiers: 0")));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void MissingCopiesAreNotReportedAsZero(int shape)
        {
            _handler.Json = new[] { "{}", "{\"scheduled_routes\":null}", "{\"scheduled_routes\":[null]}", "null" }[shape];
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId, ScheduleId, Date);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void HttpFailuresDoNotBecomeSuccessfulCopies(int scenario)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.ConnectionContent = scenario % 2 != 0;
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId, ScheduleId, Date);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void InvalidResponseUsesGenericFailure(int shape)
        {
            _handler.Json = new[] { "{private-diagnostic", "{\"scheduled_routes\":1}", string.Empty }[shape];
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.EqualTo(1));
            AssertGenericFailure();
            AssertRequest(RouteId, ScheduleId, Date);
        }

        [Test]
        public void RawIdentifiersStayUnchangedInJson()
        {
            const string route = "route.v1 /?#+%東京\"";
            const string schedule = "schedule +&é\\value";
            Assert.That(ScheduleCopiesExample.Run(new[] { "schedule-copies", route, schedule, Date }), Is.Zero);
            AssertRequest(route, schedule, Date);
            AssertNoPrivateOutput();
        }

        [Test]
        public void LeapDayIsPassedUnchanged()
        {
            Assert.That(ScheduleCopiesExample.Run(new[] { "schedule-copies", RouteId, ScheduleId, "2024-02-29" }), Is.Zero);
            AssertRequest(RouteId, ScheduleId, "2024-02-29");
        }

        [Test]
        public void PublicMethodRetainsDeclaredResultFields()
        {
            var request = new GetRouteScheduleCopiesRequest { RouteId = RouteId, ScheduleId = ScheduleId, RouteDate = Date };
            var response = new SchedulesManagerV5("unused").GetRouteScheduleCopies(request, out var error);
            Assert.That(error, Is.Null);
            Assert.That(response.ParentRouteId, Is.EqualTo("private-parent"));
            Assert.That(response.ScheduledRoutes[0].ScheduleUid, Is.EqualTo("private-schedule"));
            Assert.That(response.ScheduledRoutes[0].ChildRouteId, Is.EqualTo("private-child-one"));
            Assert.That(response.ScheduledRoutes[0].RouteDate, Is.EqualTo(Date));
            Assert.That(request.RouteId, Is.EqualTo(RouteId));
            Assert.That(request.ScheduleId, Is.EqualTo(ScheduleId));
            Assert.That(request.RouteDate, Is.EqualTo(Date));
            AssertRequest(RouteId, ScheduleId, Date);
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
                new[] { "schedule-copies" },
                new[] { "other", RouteId, ScheduleId, Date },
                new[] { "schedule-copies", " ", ScheduleId, Date },
                new[] { "schedule-copies", RouteId, " ", Date },
                new[] { "schedule-copies", "--async", ScheduleId, Date },
                new[] { "schedule-copies", RouteId, "--help", Date },
                new[] { "schedule-copies", RouteId, ScheduleId, "2026-02-29" },
                new[] { "schedule-copies", RouteId, ScheduleId, "01/01/2026" },
                new[] { "schedule-copies", RouteId, ScheduleId, Date, "--async" },
                new[] { "schedule-copies", RouteId, ScheduleId },
                null
            };
            Assert.That(ScheduleCopiesExample.Run(arguments[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            AssertNoPrivateOutput();
        }

        [Test]
        public void MissingCredentialsSendNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ScheduleCopiesExample.Run(Arguments()), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
            AssertNoPrivateOutput();
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ScheduleCopiesExample.Run(new[] { "schedule-copies", "--help" }), Is.Zero);
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("schedule-copies"));
            AssertNoPrivateOutput();
        }

        private static string[] Arguments()
        {
            return new[] { "schedule-copies", RouteId, ScheduleId, Date };
        }

        private static string Lines(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }

        private void AssertRequest(string routeId, string scheduleId, string routeDate)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/scheduled-routes/get-copies"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => !string.IsNullOrEmpty(key)), Is.Empty);
            var expected = new JObject { ["route_id"] = routeId, ["schedule_id"] = scheduleId, ["route_date"] = routeDate };
            Assert.That(JToken.DeepEquals(_handler.Body, expected), Is.True);
        }

        private void AssertGenericFailure()
        {
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Scheduled-route copies could not be read.")));
            AssertNoPrivateOutput();
        }

        private void AssertNoPrivateOutput()
        {
            foreach (var value in new[] { "unused", "private-", Date, "route4me.com", "東京", "é" })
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
            public string MediaType { get; private set; }
            public JObject Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content.Headers.ContentType?.MediaType;
                Body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                byte[] bytes = Encoding.UTF8.GetBytes(Json);
                HttpContent content = ConnectionContent ? new HttpConnectionResponseContent(bytes) : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the platform-content branch entirely in memory.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}