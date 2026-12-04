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
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DriversReadTests
    {
        private const string Origin = "https://api.route4me.com";
        private const string EndpointPath = "/api/drivers/view_drivers.php";
        private const string Key = "fixture-driver-key";
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private Func<HttpMessageHandler> _previousFactory;
        private DriverHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> RawCases() => Cases("Raw", 8);
        public static IEnumerable<TestCaseData> EncodingCases() => Cases("Encoding", 2);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 3);
        public static IEnumerable<TestCaseData> TransportCases() => Cases("Transport", 2);
        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 6);

        private static IEnumerable<TestCaseData> Cases(string group, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", Key);
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new DriverHandler();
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
        }

        [TestCaseSource(nameof(RawCases))]
        public async Task SuccessfulTextIsNotReshapedOrParsed(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                " \r\n[{\"member_id\":7,\"future\":{\"text\":\"2026-12-04T08:30:00+01:00\",\"number\":12345678901234567890.123456789}}]\r\n ",
                "{\"future_envelope\":[{\"opaque\":true}]}", "null", "", "unstructured reply", "{invalid", "\"quoted text\"", " \r\n\t "
            }[scenario];
            var result = await Request(mode);
            Assert.That(result.Item1, Is.EqualTo(_handler.Body));
            Assert.That(result.Item2, Is.Empty);
            Assert.That(_handler.Stream.Disposed, Is.True);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(EncodingCases))]
        public async Task ExistingStreamReaderDecodingIsRetained(int scenario, int mode)
        {
            _handler.Body = "[\"雪 + café\"]";
            _handler.Utf16 = scenario == 1;
            var result = await Request(mode);
            Assert.That(result.Item1, Is.EqualTo(_handler.Body));
            Assert.That(result.Item2, Is.Empty);
            Assert.That(_handler.Stream.Disposed, Is.True);
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpFailuresRetainExistingErrorConvention(int scenario, int mode)
        {
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized, HttpStatusCode.InternalServerError }[scenario];
            var result = await Request(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(TransportCases))]
        public async Task TransportAndReadFailuresRetainExistingErrorConvention(int scenario, int mode)
        {
            _handler.SendFailure = scenario == 0;
            _handler.ReadFailure = scenario == 1;
            var result = await Request(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            if (scenario == 1) Assert.That(_handler.Stream.Disposed, Is.True);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task PublicMethodsUseTheSupportedLegacyReadContract(int scenario, int mode)
        {
            _handler.Kind = scenario;
            var result = await Request(mode);
            Assert.That(result.Item1, Is.EqualTo(_handler.Body));
            Assert.That(result.Item2, Is.Empty);
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task ExactExamplePrintsOnlyAnArrayEntryCount(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                "[{\"member_id\":7,\"future\":\"synthetic-private-data\"},null]", "[]", "{\"errors\":[\"synthetic-private-data\"]}",
                "null", "{invalid", "[{\"member_id\":7}]"
            }[scenario];
            if (scenario == 5) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await DriversReadExample.RunAsync(Arguments(mode)), Is.EqualTo(scenario < 2 ? 0 : 1));
            var expected = scenario == 0 ? "Returned driver entries: 2" : scenario == 1 ? "Returned driver entries: 0" : "Driver summary unavailable.";
            Assert.That(_output.ToString().Trim(), Is.EqualTo(expected));
            AssertWire();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public async Task InvalidInputMakesNoRequest(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong-command" }, new[] { "drivers", "--unknown" }, new[] { "drivers", "--help", "--async" }
            }[scenario];
            Assert.That(await DriversReadExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MissingKeyMakesNoRequest(int mode)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await DriversReadExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await DriversReadExample.RunAsync(new[] { "drivers", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(int mode) => mode == 1 ? new[] { "drivers", "--async" } : new[] { "drivers" };

        private async Task<Tuple<string, string>> Request(int mode)
        {
            var manager = new Route4MeManager(Key);
            var result = mode == 1 ? await manager.GetDriversAsync() : Tuple.Create(manager.GetDrivers(out var error), error);
            AssertWire();
            return result;
        }

        private void AssertWire()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(EndpointPath));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.EqualTo(new[] { "api_key" }));
            Assert.That(query["api_key"], Is.EqualTo(Key));
            Assert.That(_handler.HasBody, Is.False);
            Assert.That(_handler.HasAuthorization, Is.False);
        }

        private sealed class ObservedStream : MemoryStream
        {
            public ObservedStream(byte[] bytes, bool fail) : base(bytes) { Fail = fail; }
            private bool Fail { get; }
            public bool Disposed { get; private set; }
            public override int Read(byte[] buffer, int offset, int count) => Fail ? throw new IOException("synthetic read failure") : base.Read(buffer, offset, count);
            public override int Read(Span<byte> buffer) => Fail ? throw new IOException("synthetic read failure") : base.Read(buffer);
            protected override void Dispose(bool disposing) { if (disposing) Disposed = true; base.Dispose(disposing); }
        }

        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes) { }
        }

        private sealed class DriverHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "[{\"member_id\":7}]";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public bool Utf16 { get; set; }
            public bool SendFailure { get; set; }
            public bool ReadFailure { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public bool HasBody { get; private set; }
            public bool HasAuthorization { get; private set; }
            public ObservedStream Stream { get; private set; }
            public List<HttpResponseMessage> Responses { get; } = new List<HttpResponseMessage>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                HasBody = request.Content != null;
                HasAuthorization = request.Headers.Authorization != null || request.Headers.Contains("x-api-key");
                if (SendFailure) throw new HttpRequestException("synthetic transport failure");
                var bytes = Utf16 ? Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Body)).ToArray() : Encoding.UTF8.GetBytes(Body);
                Stream = Kind == 0 ? new ObservedStream(bytes, ReadFailure) : null;
                HttpContent content = Kind == 0 ? new StreamContent(Stream)
                    : Kind == 1 ? new ByteArrayContent(bytes) : Kind == 2 ? new StringContent(Body) : new HttpConnectionResponseContent(bytes);
                var response = new HttpResponseMessage(Status) { Content = content };
                Responses.Add(response);
                return Task.FromResult(response);
            }
        }
    }
}