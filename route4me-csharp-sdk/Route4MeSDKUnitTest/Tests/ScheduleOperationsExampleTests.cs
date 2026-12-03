using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleOperationsExampleTests
    {
        private const string ScheduleBody = "{\"name\":\"Updated schedule\",\"advance_interval\":0,\"timezone\":\"UTC\",\"schedule_blacklist\":[\"2030-01-01\"],\"schedule\":[{\"mode\":\"daily\",\"start\":\"2030-01-02T03:04:05.000Z\"}]}";
        private const string RouteBody = "{\"route_id\":\"route-one\",\"schedule_uid\":\"schedule-one\",\"member_id\":0,\"vehicle_id\":\"vehicle-one\"}";
        private const string RouteResponse = "{\"data\":[{\"route_id\":\"route-one\",\"schedule_uid\":\"schedule-one\",\"member_id\":42,\"vehicle_id\":\"vehicle-one\"}],\"meta\":{\"current_page\":2,\"total\":21}}";
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _origin;
        private string _scheduleFile;
        private string _routeFile;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            _scheduleFile = Path.GetTempFileName();
            _routeFile = Path.GetTempFileName();
            File.WriteAllText(_scheduleFile, ScheduleBody);
            File.WriteAllText(_routeFile, RouteBody);
            _origin = new Uri(R4MEInfrastructureSettingsV5.Schedules).GetLeftPart(UriPartial.Authority);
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
            File.Delete(_scheduleFile);
            File.Delete(_routeFile);
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void CommandsUseExactWireContractAndTypedOutput(int operation, bool useAsync)
        {
            _handler.Json = operation == 0
                ? "{\"data\":[{\"schedule_uid\":\"schedule-one\",\"name\":\"Updated schedule\"}]}"
                : operation == 2 ? "{\"status\":true}" : RouteResponse;
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, useAsync)), Is.Zero);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            var path = "/modules/api/v5.0/recurring-routes/";
            var expectedPaths = new[] { "schedules/schedule-one", "route-schedules/route-one", "route-schedules/route-one/items", "route-schedules", "route-schedules/pagination" };
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path + expectedPaths[operation]));
            Assert.That(_handler.Method, Is.EqualTo(operation < 2 ? HttpMethod.Put : operation == 2 ? HttpMethod.Delete : HttpMethod.Get));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            if (operation == 4)
            {
                Assert.That(query["page"], Is.EqualTo("2"));
                Assert.That(query["per_page"], Is.EqualTo("7"));
                Assert.That(query["with_pagination"], Is.EqualTo("1"));
                Assert.That(_output.ToString(), Does.Contain("Page 2; total 21."));
            }
            else
            {
                Assert.That(Array.FindAll(query.AllKeys, key => !string.IsNullOrEmpty(key)), Is.Empty);
            }
            if (operation < 3)
            {
                Assert.That(_handler.ContentType, Is.EqualTo("application/json"));
                var expected = operation == 0 ? ScheduleBody : operation == 1 ? RouteBody : "{}";
                Assert.That(JToken.DeepEquals(ReadJson(_handler.Body), ReadJson(expected)), Is.True, _handler.Body);
            }
            else
            {
                Assert.That(_handler.Body, Is.Null);
            }
            Assert.That(File.ReadAllText(_scheduleFile), Is.EqualTo(ScheduleBody));
            Assert.That(File.ReadAllText(_routeFile), Is.EqualTo(RouteBody));
            Assert.That(_output.ToString(), Does.Contain(operation == 0 ? "schedule-one: Updated schedule"
                : operation == 2 ? "The API acknowledged the route schedule item deletion request." : "route-one: schedule=schedule-one, member=42, vehicle=vehicle-one"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void HttpFailureDoesNotPrintResponseDiagnostics(int operation, bool useAsync)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "{\"status\":false,\"messages\":{\"error\":[\"private diagnostic unused\"]}}";
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, useAsync)), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("private diagnostic").And.Not.Contain("unused"));
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void MissingDataOrFalseStatusDoesNotReportSuccess(int operation, bool useAsync)
        {
            _handler.Json = operation == 2 ? "{\"status\":false}" : "{}";
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, useAsync)), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("Received").And.Not.Contain("acknowledged"));
        }

        [TestCase(3, false)]
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void EmptyListsAreSuccessful(int operation, bool useAsync)
        {
            _handler.Json = "{\"data\":[]}";
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, useAsync)), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Received 0 route schedules."));
            Assert.That(_handler.Requests, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void AsyncWritesAreRejectedBeforeSending(int operation)
        {
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, true)), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ConnectionErrorsCannotReportSuccessfulWrites(int operation)
        {
            _handler.ConnectionContent = true;
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = operation == 2 ? "{\"status\":true}" : RouteResponse;
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, false)), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("Received").And.Not.Contain("acknowledged"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ConnectionResponsesUseTypedDataOrHttpAcknowledgement(int operation)
        {
            _handler.ConnectionContent = true;
            _handler.Status = HttpStatusCode.Accepted;
            _handler.Json = operation == 0 ? "{\"data\":[{\"schedule_uid\":\"schedule-one\",\"name\":\"Updated schedule\"}]}"
                : operation == 2 ? "{\"status\":false}" : RouteResponse;
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, false)), Is.Zero);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain(operation == 0 ? "schedule-one: Updated schedule"
                : operation == 2 ? "The API acknowledged the route schedule item deletion request."
                : "route-one: schedule=schedule-one, member=42, vehicle=vehicle-one"));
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
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var cases = new[]
            {
                Array.Empty<string>(), new[] { "schedules" }, new[] { "schedules", "unknown" },
                new[] { "schedules", "list", "0", "7" }, new[] { "schedules", "list", "2", "-1" },
                new[] { "schedules", "list", "2" }, new[] { "schedules", "update", "id" },
                new[] { "schedules", "delete-items", "--async" }, new[] { "schedules", "delete-items", "--help", "--async" },
                new[] { "schedules", "update-route", " ", _routeFile },
                new[] { "schedules", "delete-items", ".." }, new[] { "schedules", "delete-items", "--unknown" }
            };
            Assert.That(ScheduleOperationsExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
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
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        public void InvalidPayloadDoesNotSendARequest(int scenario)
        {
            var payloads = new[]
            {
                "{", "null", "[]", "{}", "{\"unknown\":1}", "{\"schedule_uid\":\"other\"}", "{\"route_id\":\"other\"}", "",
                "{\"name\":null}", "{\"advance_interval\":\"2\"}", "{\"name\":\"first\",\"name\":\"second\"}",
                "{\"schedule\":[{\"start\":1,\"start\":2}]}", "{\"name\":\"first\"} {\"name\":\"second\"}", "{\"Name\":\"first\"}",
                "{\"member_id\":\"42\"}", "{\"member_id\":null}"
            };
            int operation = scenario == 6 || scenario >= 14 ? 1 : 0;
            string file = operation == 1 ? _routeFile : _scheduleFile;
            File.WriteAllText(file, payloads[scenario]);
            if (scenario == 7) File.Delete(file);
            Assert.That(ScheduleOperationsExample.Run(Arguments(operation, false)), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Test]
        public void HelpDoesNotRequireCredentialsOrSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ScheduleOperationsExample.Run(new[] { "schedules", "--help" }), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("delete-items"));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Test]
        public void MissingCredentialsDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ScheduleOperationsExample.Run(Arguments(2, false)), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        private string[] Arguments(int operation, bool useAsync)
        {
            var cases = new[]
            {
                new[] { "schedules", "update", "schedule-one", _scheduleFile },
                new[] { "schedules", "update-route", "route-one", _routeFile },
                new[] { "schedules", "delete-items", "route-one" },
                new[] { "schedules", "list" },
                new[] { "schedules", "list", "2", "7" }
            };
            var args = new List<string>(cases[operation]);
            if (useAsync) args.Add("--async");
            return args.ToArray();
        }

        private static JToken ReadJson(string json)
        {
            return JsonConvert.DeserializeObject<JToken>(json, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool ConnectionContent { get; set; }
            public string Json { get; set; } = RouteResponse;
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Body { get; private set; }
            public string Authorization { get; private set; }
            public string ContentType { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                ContentType = request.Content?.Headers.ContentType?.MediaType;
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(Json);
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