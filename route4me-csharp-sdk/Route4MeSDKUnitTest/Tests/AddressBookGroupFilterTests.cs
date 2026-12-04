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
    public class AddressBookGroupFilterTests
    {
        private const string Payload = "{\"results\":[{\"address_id\":9007199254740993,\"address_alias\":\"fixture 雪\",\"cached_lat\":0,\"cached_lng\":-0.5,\"address_custom_data\":{\"date\":\"2030-01-01T12:00:00.000Z\",\"unknown\":[null,false,0]},\"schedule\":{\"future\":{}},\"schedule_blacklist\":null,\"future\":{\"enabled\":false}}],\"total\":1,\"fields\":null,\"future_envelope\":{\"date\":\"2030-01-01\"}}";
        private const string Request = "{\"rules\":{\"condition\":\"AND\",\"rules\":[{\"field\":\"address_1\",\"operator\":\"contains\",\"value\":\"2030-01-01T12:00:00.000Z\"}],\"valid\":false},\"fields\":[\"address_id\",\"schedule\"],\"order_by\":[[\"address_1\",\"desc\"]],\"bounding_box\":{\"top\":0,\"left\":-1.5,\"bottom\":-2,\"right\":3},\"future\":{\"values\":[null,false,0,9007199254740993,\"雪\"]}}";
        private static readonly string[] Envelopes = { "{}", "{\"results\":null}", "{\"results\":[]}", "{\"results\":[{}]}", "{\"results\":[],\"total\":0,\"fields\":[]}" };
        private static readonly string[] Invalid = { "null", "[]", "true", "0", "\"text\"", "", "{", "{\"results\":{}}", "{\"results\":[null]}", "{\"results\":[1]}", "{\"results\":[[]]}", "{} {}", "{\"results\":[],\"results\":[]}" };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.ContactsFilterByGroupRules).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;
        private string _requestFile;
        private int _previousRetryCount;
        private bool _previousCircuitBreaker;

        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4);
        public static IEnumerable<TestCaseData> EnvelopeCases() => Cases("Envelope", 5);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 13);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 8);
        public static IEnumerable<TestCaseData> OwnerCases() => Cases("Owner", 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 3);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 5);
        public static IEnumerable<TestCaseData> TransportCases() => Cases("Transport", 2);

        public static IEnumerable<TestCaseData> BodyCases() => Cases("Body", 2);
        public static IEnumerable<TestCaseData> DisplayCases() => Cases("Display", 4);
        public static IEnumerable<TestCaseData> InputCases() => Cases("Input", 7);
        public static IEnumerable<TestCaseData> FileCases() => Cases("File", 8);

        private static IEnumerable<TestCaseData> Cases(string group, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode == 1).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousRetryCount = Route4MeConfig.RetryCount;
            _previousCircuitBreaker = Route4MeConfig.EnableCircuitBreaker;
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
            _requestFile = Path.GetTempFileName();
            File.WriteAllText(_requestFile, Request);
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
            File.Delete(_requestFile);
            Route4MeConfig.RetryCount = _previousRetryCount;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuitBreaker;
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task KeepsCompleteContactEnvelopeAndRequest(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(result.Item1, Parse(Payload)), Is.True);
            var contact = result.Item1["results"][0];
            Assert.That(contact["address_id"].Value<long>(), Is.EqualTo(9007199254740993L));
            Assert.That(contact["cached_lat"].Value<int>(), Is.Zero);
            Assert.That(contact["address_custom_data"]["date"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(contact["address_custom_data"]["date"].Value<string>(), Is.EqualTo("2030-01-01T12:00:00.000Z"));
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
            _handler.Status = scenario < 4 ? HttpStatusCode.BadRequest : new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.NotAcceptable, HttpStatusCode.InternalServerError }[scenario - 4];
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.Keys, Is.EquivalentTo(new[] { _handler.Kind == 0 ? "Response" : "ErrorMessageContent" }));
            Assert.That(result.Item2.Messages.Values.Single().Single(), Is.EqualTo(Payload));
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
            result.Item1["results"][0]["address_custom_data"]["local"] = true;
            Assert.That(result.Item1["results"][0]["address_custom_data"]["local"].Value<bool>(), Is.True);
            Assert.That(result.Item1.ToString(), Does.Contain("2030-01-01T12:00:00.000Z"));
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task CompiledExamplePrintsOnlyTheReturnedCount(int scenario, bool asynchronous)
        {
            _handler.Body = scenario == 0 ? "{\"results\":[]}" : scenario == 1 ? Payload : "{\"results\":[{},{}]}";
            Assert.That(await AddressBookGroupFilterExample.RunAsync(Arguments(asynchronous)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Returned address-book contacts: " + scenario));
            AssertWire("all");
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task CompiledExampleDoesNotInventAnEmptyCollection(int scenario, bool asynchronous)
        {
            _handler.Body = new[] { "{}", "{\"results\":null}", "null", "{", Payload }[scenario];
            if (scenario == 4) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await AddressBookGroupFilterExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Address-book contacts unavailable."));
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
            Assert.ThrowsAsync<ObjectDisposedException>(async () => await _handler.RequestContent.ReadAsStringAsync());
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingKeyMakesNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AddressBookGroupFilterExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(2));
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
                new[] { "address-book-group-filter", "--unexpected" },
                new[] { "address-book-group-filter", "--async", "--async" },
                new[] { "address-book-group-filter", "--help", "--async" },
                new[] { "address-book-group-filter", "--api-key", "fixture-private" }
            }[scenario];
            Assert.That(await AddressBookGroupFilterExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("fixture-private"));
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AddressBookGroupFilterExample.RunAsync(new[] { "address-book-group-filter", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(BodyCases))]
        public async Task PreservesMinimalAndOpaqueOptionalBodies(int scenario, bool asynchronous)
        {
            var request = (JObject)Parse(scenario == 0 ? "{\"rules\":{}}" : "{\"rules\":{},\"order_by\":{},\"fields\":null,\"unknown\":false}");
            var result = await ReadRequest(asynchronous, request);
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(Parse(_handler.RequestBody), request), Is.True);
        }

        [TestCaseSource(nameof(DisplayCases))]
        public async Task OptionalDisplayIsTheOnlyQueryField(int scenario, bool asynchronous)
        {
            var display = new[] { null, "all", "routed", "unrouted" }[scenario];
            var result = await Read(asynchronous, display);
            Assert.That(result.Item2, Is.Null);
            AssertWire(display);
        }

        [TestCaseSource(nameof(InputCases))]
        public void InvalidSdkInputsFailBeforeTransport(int scenario, bool asynchronous)
        {
            var request = scenario == 0 ? null : scenario == 1 ? new JObject() : (JObject)Parse(Request);
            if (scenario == 2) request["rules"] = null;
            if (scenario == 3) request["rules"] = new JArray();
            var display = scenario < 4 ? null : new[] { "", "ALL", "invalid" }[scenario - 4];
            Assert.That(async () => await ReadRequest(asynchronous, request, display), Throws.InstanceOf<ArgumentException>());
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(FileCases))]
        public async Task InvalidExampleFileMakesNoRequest(int scenario, bool asynchronous)
        {
            if (scenario == 0) File.Delete(_requestFile);
            else File.WriteAllText(_requestFile, new[] { "", "null", "[]", "{}", "{\"rules\":null}", "{\"rules\":{},\"rules\":{}}", "{\"rules\":{}} {}" }[scenario - 1]);
            Assert.That(await AddressBookGroupFilterExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The request file must contain one JSON object with a rules object."));
        }

        private string[] Arguments(bool asynchronous) => asynchronous
            ? new[] { "address-book-group-filter", _requestFile, "all", "--async" } : new[] { "address-book-group-filter", _requestFile, "all" };

        private static async Task<Tuple<JObject, ResultResponse>> Read(bool asynchronous, string display = null)
        {
            return await ReadRequest(asynchronous, (JObject)Parse(Request), display);
        }

        private static async Task<Tuple<JObject, ResultResponse>> ReadRequest(bool asynchronous, JObject request, string display = null)
        {
            var before = request?.ToString(Formatting.None);
            var manager = new AddressBookContactsManagerV5("fixture-bearer");
            var result = asynchronous ? await manager.FilterAddressBookContactsByGroupRulesAsync(request, display)
                : Tuple.Create(manager.FilterAddressBookContactsByGroupRules(request, out var error, display), error);
            Assert.That(request?.ToString(Formatting.None), Is.EqualTo(before));
            return result;
        }

        private static JToken Parse(string json)
        {
            using (var input = new StringReader(json))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                return JToken.ReadFrom(reader);
        }

        private void AssertWire(string display = null)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/address-book/groups/filter/all"));
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            Assert.That(JToken.DeepEquals(Parse(_handler.RequestBody), Parse(Request)), Is.True);
            Assert.That(_handler.ContentType, Is.EqualTo("application/json; charset=utf-8"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.EquivalentTo(display == null ? Array.Empty<string>() : new[] { "display" }));
            Assert.That(query["display"], Is.EqualTo(display));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.ThrowsAsync<ObjectDisposedException>(async () => await _handler.RequestContent.ReadAsStringAsync());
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
            public string RequestBody { get; private set; }
            public string ContentType { get; private set; }
            public HttpContent RequestContent { get; private set; }
            public string Authorization { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                RequestContent = request.Content;
                RequestBody = await request.Content.ReadAsStringAsync();
                ContentType = request.Content.Headers.ContentType.ToString();
                Authorization = request.Headers.Authorization?.ToString();
                if (Failure == 1) throw new HttpRequestException("Synthetic transport failure.");
                if (Failure == 2) throw new TaskCanceledException("Synthetic canceled request.");
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = Kind == 0 ? new StreamContent(new MemoryStream(bytes))
                    : Kind == 1 ? new HttpConnectionResponseContent(bytes) : Kind == 2 ? new StringContent(Body) : new ByteArrayContent(bytes);
                var response = new ObservedResponse(Status) { Content = content };
                Responses.Add(response);
                return response;
            }
        }
    }
}