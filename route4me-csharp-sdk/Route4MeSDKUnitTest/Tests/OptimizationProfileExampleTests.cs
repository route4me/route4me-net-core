using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
    public class OptimizationProfileExampleTests
    {
        private const string ProfileId = "fixture-profile";
        private const string ProfileResponse = "{\"data\":{\"optimization_profile_id\":\"fixture-profile\",\"profile_name\":\"Fixture profile\"}}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.OptimizationProfiles).GetLeftPart(UriPartial.Authority);
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private string _inputFile;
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
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            _inputFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(_inputFile, "{\"profile_name\":\"Caller name\",\"is_default\":false}");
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
            File.Delete(_inputFile);
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [Test]
        public void RetrievesOnlyTheSelectedProfile()
        {
            Assert.That(OptimizationProfileExample.Run(Arguments("get")), Is.Zero);
            AssertRequest(HttpMethod.Get);
            Assert.That(_handler.RequestBody, Is.Null);
            Assert.That(_output.ToString(), Does.Contain("Profile ID: fixture-profile"));
            Assert.That(_output.ToString(), Does.Contain("Profile name: Fixture profile"));
        }

        [TestCase("profile.with.dots", "profile.with.dots", TestName = "RawDotsRemainOneProfileId")]
        [TestCase("profile name", "profile%20name", TestName = "RawSpacesRemainOneProfileId")]
        [TestCase("profilé", "profil%C3%A9", TestName = "RawUnicodeRemainsOneProfileId")]
        [TestCase("group/profile", "group%2Fprofile", TestName = "RawSlashRemainsOneProfileId")]
        [TestCase("profile?x=1#part", "profile%3Fx%3D1%23part", TestName = "RawQueryAndFragmentRemainOneProfileId")]
        [TestCase("profile%2Fname", "profile%252Fname", TestName = "RawPercentEscapeIsNotDecoded")]
        public void RawIdIsEncodedOnce(string rawId, string encodedId)
        {
            Assert.That(OptimizationProfileExample.Run(new[] { "optimization-profile", "get", rawId }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/optimization-profiles/" + encodedId));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.Uri.Fragment, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void UpdatePreservesCallerJson(int scenario)
        {
            var payloads = new[]
            {
                "{\"profile_name\":\"Caller-selected name\",\"is_default\":false}",
                "{\"profile_name\":\"2026-01-01T00:00:00.000Z\",\"is_default\":true,\"avoid_highways\":false,\"driver_id\":0,\"avoidance_zones_ids\":[]}",
                "{\"profile_name\":\"Quoted \\\"name\\\" and café\",\"is_default\":false,\"route_name\":\"Caller route\"}"
            };
            File.WriteAllText(_inputFile, payloads[scenario]);
            Assert.That(OptimizationProfileExample.Run(Arguments("update")), Is.Zero);
            AssertRequest(HttpMethod.Put);
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };
            Assert.That(JToken.DeepEquals(JsonConvert.DeserializeObject<JObject>(_handler.RequestBody, settings),
                JsonConvert.DeserializeObject<JObject>(payloads[scenario], settings)), Is.True);
            Assert.That(_output.ToString(), Does.Contain("Optimization profile updated."));
        }

        [Test]
        public void DeletesOnlyTheSelectedProfile()
        {
            _handler.Body = "{\"status\":true}";
            Assert.That(OptimizationProfileExample.Run(Arguments("delete")), Is.Zero);
            AssertRequest(HttpMethod.Delete);
            Assert.That(JObject.Parse(_handler.RequestBody).Count, Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Optimization profile deleted."));
        }

        [TestCase("get", "stream", TestName = "GetRejectsHttpFailureStream")]
        [TestCase("update", "stream", TestName = "UpdateRejectsHttpFailureStream")]
        [TestCase("delete", "stream", TestName = "DeleteRejectsHttpFailureStream")]
        [TestCase("get", "connection", TestName = "GetRejectsHttpFailureConnection")]
        [TestCase("update", "connection", TestName = "UpdateRejectsHttpFailureConnection")]
        [TestCase("delete", "connection", TestName = "DeleteRejectsHttpFailureConnection")]
        public void HttpFailureNeverReportsSuccess(string operation, string contentKind)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ContentKind = contentKind;
            _handler.Body = "{\"status\":true,\"data\":{\"optimization_profile_id\":\"fixture-profile\",\"profile_name\":\"diagnostic unused\"}}";
            Assert.That(OptimizationProfileExample.Run(Arguments(operation)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to complete the optimization profile operation."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void UnusableResponsesReturnFailure(int scenario)
        {
            var operations = new[] { "get", "update", "delete" };
            _handler.Body = scenario >= 3 ? "{" : scenario == 2 ? "{\"status\":false}" : "{}";
            Assert.That(OptimizationProfileExample.Run(Arguments(operations[scenario % 3])), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to complete the optimization profile operation."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void InvalidArgumentsDoNotSendRequests(int scenario)
        {
            var cases = new[]
            {
                new[] { "optimization-profile" },
                new[] { "optimization-profile", "create", ProfileId },
                new[] { "optimization-profile", "get", "--async" },
                new[] { "optimization-profile", "delete", "../other" },
                new[] { "optimization-profile", "get", "." },
                new[] { "optimization-profile", "update", ProfileId },
                new[] { "optimization-profile", "get", ProfileId, "extra" },
                new[] { "optimization-profile", "delete", "" }
            };
            Assert.That(OptimizationProfileExample.Run(cases[scenario]), Is.EqualTo(2));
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
        [TestCase(9)]
        public void InvalidUpdatePayloadDoesNotSendRequests(int scenario)
        {
            var payloads = new[]
            {
                "{", "null", "[]", "{\"profile_name\":\"missing default flag\"}",
                "{\"is_default\":false,\"unknown_field\":\"diagnostic unused\"}",
                "{\"is_default\":false,\"route_name\":null}",
                "{\"is_default\":false,\"is_default\":true}",
                "{\"is_default\":false} {}",
                "{\"is_default\":\"false\"}",
                "{\"is_default\":false,\"ProfileName\":\"wrong wire name\"}"
            };
            File.WriteAllText(_inputFile, payloads[scenario]);
            Assert.That(OptimizationProfileExample.Run(Arguments("update")), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("diagnostic unused"));
            Assert.That(_output.ToString(), Does.Not.Contain(_inputFile));
        }

        [Test]
        public void MissingInputFileDoesNotSendRequests()
        {
            File.Delete(_inputFile);
            Assert.That(OptimizationProfileExample.Run(Arguments("update")), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OptimizationProfileExample.Run(new[] { "optimization-profile", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingKeySendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OptimizationProfileExample.Run(Arguments("get")), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private string[] Arguments(string operation)
        {
            return operation == "update"
                ? new[] { "optimization-profile", operation, ProfileId, _inputFile }
                : new[] { "optimization-profile", operation, ProfileId };
        }

        private void AssertRequest(HttpMethod method)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/optimization-profiles/" + ProfileId));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = ProfileResponse;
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

        // Exercises the SDK branch for the platform's internal content type without a live request.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}