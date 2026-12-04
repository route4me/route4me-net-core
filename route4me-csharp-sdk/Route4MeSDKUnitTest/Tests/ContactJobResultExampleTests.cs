using System;
using System.Collections;
using System.Collections.Generic;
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
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ContactJobResultExampleTests
    {
        private const string Origin = "https://wh.route4me.com";
        private const string PathPrefix = "/modules/api/v5.0/address-book/job-tracker/result/";
        private const string JobId = "00000000-0000-0000-0000-000000000042";
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;
        private int _previousRetry;
        private bool _previousCircuit;

        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4);
        public static IEnumerable<TestCaseData> StateCases() => Cases("State", 4);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 4);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 3);
        public static IEnumerable<TestCaseData> IdentifierCases() => Cases("Identifier", 6);
        public static IEnumerable<TestCaseData> SdkCases() => Cases("Sdk", 3);

        private static IEnumerable<TestCaseData> Cases(string group, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousRetry = Route4MeConfig.RetryCount;
            _previousCircuit = Route4MeConfig.EnableCircuitBreaker;
            Route4MeConfig.RetryCount = 0;
            Route4MeConfig.EnableCircuitBreaker = false;
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "fixture-bearer");
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var client = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
            foreach (var response in _handler.Responses) response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            _output.Dispose();
            Route4MeConfig.RetryCount = _previousRetry;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuit;
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task CompiledExampleReadsOneJobWithoutCreatingOrPolling(int scenario, int mode)
        {
            _handler.Kind = scenario;
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("SDK job result status flag: true"));
            AssertWire(JobId);
        }

        [TestCaseSource(nameof(StateCases))]
        public async Task OutputDescribesOnlyTheExistingSdkFlag(int scenario, int mode)
        {
            _handler.Body = new[] { "{\"status\":false}", "{}", "{\"future\":[1,2]}", "{\"status\":true,\"future\":{\"account\":\"synthetic-private\"}}" }[scenario];
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("SDK job result status flag: " + (scenario == 3 ? "true" : "false")));
            AssertWire(JobId);
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpErrorsDoNotDisplayASuccessShapedBody(int scenario, int mode)
        {
            _handler.Kind = scenario;
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.InternalServerError }[scenario];
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Address-book job result unavailable."));
            AssertWire(JobId);
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task NullAndUnreadableRepliesAreUnavailable(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "", "{" }[scenario];
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Address-book job result unavailable."));
            AssertWire(JobId);
        }

        [TestCaseSource(nameof(IdentifierCases))]
        public async Task RawJobIdIsOneEncodedPathSegment(int scenario, int mode)
        {
            var raw = new[] { JobId, "part/second", "a?b#c", "%2F", "a\\b", "雪 +" }[scenario];
            var encoded = new[] { JobId, "part%2Fsecond", "a%3Fb%23c", "%252F", "a%5Cb", "%E9%9B%AA%20%2B" }[scenario];
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode, raw)), Is.Zero);
            AssertWire(encoded);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("SDK job result status flag: true"));
        }

        [TestCaseSource(nameof(SdkCases))]
        public async Task ActualSdkMethodsRetainTypedAndMissingStatusBehavior(int scenario, int mode)
        {
            _handler.Body = new[] { "{\"status\":true,\"status_code\":201,\"is_success_status_code\":true}", "{\"status\":false}", "{}" }[scenario];
            var manager = new AddressBookContactsManagerV5("fixture-bearer");
            Tuple<StatusResponse, ResultResponse> result;
            if (mode == 1) result = await manager.GetContactsJobResultAsync(JobId);
            else result = Tuple.Create(manager.GetContactsJobResult(JobId, out var error), error);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Status, Is.EqualTo(scenario == 0));
            Assert.That(result.Item1.StatusCode, Is.EqualTo(scenario == 0 ? (int?)201 : null));
            Assert.That(result.Item1.IsSuccessStatusCode, Is.EqualTo(scenario == 0));
            Assert.That(_output.ToString(), Is.Empty);
            AssertWire(JobId);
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
        public async Task InvalidInputMakesNoRequest(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong-command", JobId }, new[] { "address-book-job-result" },
                new[] { "address-book-job-result", "--async" }, new[] { "address-book-job-result", "--help", "--async" },
                new[] { "address-book-job-result", JobId, "--async", "--async" }, new[] { "address-book-job-result", JobId, "--unknown" },
                new[] { "address-book-job-result", " " }, new[] { "address-book-job-result", null },
                new[] { "address-book-job-result", "." }, new[] { "address-book-job-result", ".." }
            }[scenario];
            Assert.That(await ContactJobResultExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MissingKeyMakesNoRequest(int mode)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await ContactJobResultExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await ContactJobResultExample.RunAsync(new[] { "address-book-job-result", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(int mode, string jobId = JobId) => mode == 1
            ? new[] { "address-book-job-result", jobId, "--async" } : new[] { "address-book-job-result", jobId };

        private void AssertWire(string encodedId)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(PathPrefix + encodedId));
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(_handler.BodyPresent, Is.False);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes) { }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"status\":true}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public bool BodyPresent { get; private set; }
            public string Authorization { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                BodyPresent = request.Content != null;
                Authorization = request.Headers.Authorization?.ToString();
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = Kind == 0 ? new StreamContent(new MemoryStream(bytes))
                    : Kind == 1 ? new HttpConnectionResponseContent(bytes) : Kind == 2 ? new StringContent(Body) : new ByteArrayContent(bytes);
                var response = new ObservedResponse(Status) { Content = content };
                Responses.Add(response);
                return Task.FromResult<HttpResponseMessage>(response);
            }
        }
    }
}