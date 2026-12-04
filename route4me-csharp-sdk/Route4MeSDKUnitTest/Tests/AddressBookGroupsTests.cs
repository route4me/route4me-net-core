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

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
    public class AddressBookGroupsTests
    {
        private const string Payload = "{\"results\":[{\"group_id\":\"00042\",\"group_name\":\"fixture 雪\",\"group_color\":\"#000000\",\"group_icon\":\"fixture-icon\",\"member_id\":9007199254740993,\"filter\":{\"condition\":\"OR\",\"rules\":[{\"value\":\"2030-01-01T12:00:00.000Z\"},{\"rules\":[null,false,0,\"text\",{}]}],\"unknown\":[]},\"future\":{\"enabled\":false}}],\"future_envelope\":{\"date\":\"2030-01-01\"}}";
        private static readonly string[] Envelopes = { "{}", "{\"results\":null}", "{\"results\":[]}", "{\"results\":[{}]}", "{\"results\":[{\"filter\":null}]}" };
        private static readonly string[] Invalid = { "null", "[]", "true", "0", "\"text\"", "", "{", "{\"results\":{}}", "{\"results\":[null]}", "{\"results\":[1]}", "{\"results\":[{\"filter\":[]}]}", "{} {}", "{\"results\":[],\"results\":[]}" };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.AddressBookGroups).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4);
        public static IEnumerable<TestCaseData> EnvelopeCases() => Cases("Envelope", 5);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 13);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 6);
        public static IEnumerable<TestCaseData> OwnerCases() => Cases("Owner", 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 3);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 5);
        public static IEnumerable<TestCaseData> TransportCases() => Cases("Transport", 2);

        private static IEnumerable<TestCaseData> Cases(string group, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode == 1).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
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
                var client = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
            foreach (var response in _handler.Responses) response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            _output.Dispose();
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task KeepsEnvelopeGroupFieldsAndOpaqueFilters(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(result.Item1, Parse(Payload)), Is.True);
            var group = result.Item1["results"][0];
            Assert.That(group["group_id"].Value<string>(), Is.EqualTo("00042"));
            Assert.That(group["member_id"].Type, Is.EqualTo(JTokenType.Integer));
            Assert.That(group["member_id"].Value<long>(), Is.EqualTo(9007199254740993L));
            Assert.That(group["filter"]["rules"][0]["value"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(group["filter"]["rules"][0]["value"].Value<string>(), Is.EqualTo("2030-01-01T12:00:00.000Z"));
            AssertWire();
        }

        [TestCaseSource(nameof(EnvelopeCases))]
        public async Task MissingNullAndEmptyArePreserved(int scenario, bool asynchronous)
        {
            _handler.Body = Envelopes[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(result.Item1, Parse(_handler.Body)), Is.True);
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidResponsesProduceReadingErrors(int scenario, bool asynchronous)
        {
            _handler.Body = Invalid[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.Keys, Is.EquivalentTo(new[] { "Error" }));
            Assert.That(result.Item2.Messages["Error"], Has.Length.EqualTo(1));
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpRejectionsAreNotSuccessfulCollections(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario % 4;
            _handler.Status = scenario < 4 ? HttpStatusCode.BadRequest : scenario == 4 ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages, Is.Not.Empty);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
            AssertWire();
        }

        [TestCaseSource(nameof(OwnerCases))]
        public async Task ReturnedJsonIsUsableAfterTheResponseOwnerIsDisposed(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
            result.Item1["results"][0]["filter"]["local"] = true;
            Assert.That(result.Item1["results"][0]["filter"]["local"].Value<bool>(), Is.True);
            Assert.That(result.Item1.ToString(), Does.Contain("2030-01-01T12:00:00.000Z"));
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task CompiledExamplePrintsOnlyTheReturnedCount(int scenario, bool asynchronous)
        {
            _handler.Body = scenario == 0 ? "{\"results\":[]}" : scenario == 1 ? Payload : "{\"results\":[{},{}]}";
            Assert.That(await AddressBookGroupsExample.RunAsync(Arguments(asynchronous)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Returned address-book groups: " + scenario));
            AssertWire();
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task CompiledExampleDoesNotInventAnEmptyCollection(int scenario, bool asynchronous)
        {
            _handler.Body = new[] { "{}", "{\"results\":null}", "null", "{", Payload }[scenario];
            if (scenario == 4) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await AddressBookGroupsExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Address-book groups unavailable."));
        }

        [TestCaseSource(nameof(TransportCases))]
        public async Task TransportFailuresKeepTheSdkErrorConvention(int scenario, bool asynchronous)
        {
            _handler.Failure = scenario + 1;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages, Is.Not.Empty);
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingKeyMakesNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AddressBookGroupsExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public async Task InvalidArgumentsMakeNoRequest(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong-command" },
                new[] { "address-book-groups", "--unexpected" },
                new[] { "address-book-groups", "--async", "--async" },
                new[] { "address-book-groups", "--help", "--async" },
                new[] { "address-book-groups", "--api-key", "fixture-private" }
            }[scenario];
            Assert.That(await AddressBookGroupsExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("fixture-private"));
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AddressBookGroupsExample.RunAsync(new[] { "address-book-groups", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(bool asynchronous) => asynchronous
            ? new[] { "address-book-groups", "--async" } : new[] { "address-book-groups" };

        private static async Task<Tuple<JObject, ResultResponse>> Read(bool asynchronous)
        {
            var manager = new AddressBookContactsManagerV5("fixture-bearer");
            if (asynchronous) return await manager.GetAddressBookGroupsAsync();
            return Tuple.Create(manager.GetAddressBookGroups(out var error), error);
        }

        private static JToken Parse(string json)
        {
            using (var input = new StringReader(json))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                return JToken.ReadFrom(reader);
        }

        private void AssertWire()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/address-book/groups"));
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            Assert.That(_handler.BodyPresent, Is.False);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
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
            public string Body { get; set; } = Payload;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Failure { get; set; }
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
                if (Failure == 1) throw new HttpRequestException("Synthetic transport failure.");
                if (Failure == 2) throw new TaskCanceledException("Synthetic canceled request.");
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