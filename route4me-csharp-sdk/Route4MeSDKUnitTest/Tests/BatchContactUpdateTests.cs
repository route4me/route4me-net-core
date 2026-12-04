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
    public class BatchContactUpdateTests
    {
        private const string Contacts = "[{\"address_id\":42,\"first_name\":\"fixture-updated\",\"cached_lat\":0,\"cached_lng\":-0.5,\"address_custom_data\":{\"flag\":\"synthetic\"},\"schedule\":[],\"schedule_blacklist\":[]}]";
        private const string Envelope = "{\"results\":" + Contacts + ",\"unknown\":{\"future\":true}}";
        private const string Request = "{\"address_ids\":[42,9007199254740993],\"address_1\":\"fixture address\",\"first_name\":\"fixture-updated\",\"cached_lat\":0,\"cached_lng\":-0.5,\"curbside_lat\":null,\"curbside_lng\":null,\"address_stop_type\":\"DELIVERY\"}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.ContactsUpdateMultiple).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;
        private string _requestFile;
        private int _previousRetry;
        private bool _previousCircuit;

        public static IEnumerable<TestCaseData> EnvelopeCases() => Cases("Envelope", 4, 4);
        public static IEnumerable<TestCaseData> LegacyCases() => Cases("Legacy", 4, 4);
        public static IEnumerable<TestCaseData> NormalizerCases() => Cases("Normalizer", 2, 4);
        public static IEnumerable<TestCaseData> StateCases() => Cases("State", 6, 4);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 8, 4);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 5, 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 3, 2);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 5, 2);
        public static IEnumerable<TestCaseData> FileCases() => Cases("File", 10, 2);

        private static IEnumerable<TestCaseData> Cases(string group, int count, int modes)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < modes; mode++)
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
            _requestFile = Path.GetTempFileName();
            File.WriteAllText(_requestFile, Request);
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
            File.Delete(_requestFile);
            Route4MeConfig.RetryCount = _previousRetry;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuit;
        }

        [TestCaseSource(nameof(EnvelopeCases))]
        public async Task ReadsDocumentedResultsThroughEachPublicEntryPoint(int scenario, int mode)
        {
            _handler.Kind = scenario;
            AssertContacts(await Update(mode));
            AssertWire();
        }

        [TestCaseSource(nameof(LegacyCases))]
        public async Task PreservesBareArrayCompatibility(int scenario, int mode)
        {
            _handler.Body = Contacts;
            _handler.Kind = scenario;
            AssertContacts(await Update(mode));
            AssertWire();
        }

        [TestCaseSource(nameof(NormalizerCases))]
        public async Task EnvelopeKeepsExistingNumericAndContactNormalization(int scenario, int mode)
        {
            var json = scenario == 0
                ? "[{\"address_id\":9007199254740993,\"cached_lat\":0.12345678901234567890123456789,\"cached_lng\":-2.5e-10,\"address_revenue\":1.234567890123456789e20,\"address_custom_data\":{\"numeric\":0.12345678901234567890123456789,\"integer\":9007199254740993,\"text\":\"000123.4567890123456789\",\"date\":\"2030-01-01T12:00:00.000Z\"}}]"
                : "[{\"schedule_blacklist\":[[\"fixture\"]],\"address_alias\":\"normalizer-control\"}]";
            AddressBookContact[] expected;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                expected = stream.ReadObjectNew<AddressBookContact[]>();
            _handler.Body = "{\"results\":" + json + "}";
            var result = await Update(mode);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Has.Length.EqualTo(expected.Length));
            Assert.That(result.Item1[0].AddressId, Is.EqualTo(expected[0].AddressId));
            Assert.That(result.Item1[0].CachedLat, Is.EqualTo(expected[0].CachedLat));
            Assert.That(result.Item1[0].CachedLng, Is.EqualTo(expected[0].CachedLng));
            Assert.That(result.Item1[0].AddressRevenue, Is.EqualTo(expected[0].AddressRevenue));
            Assert.That(result.Item1[0].AddressCustomData, Is.EqualTo(expected[0].AddressCustomData));
            Assert.That(result.Item1[0].ScheduleBlacklist, Is.EqualTo(expected[0].ScheduleBlacklist));
            Assert.That(result.Item1[0].AddressAlias, Is.EqualTo(expected[0].AddressAlias));
        }

        [TestCaseSource(nameof(StateCases))]
        public async Task KeepsNullAndEmptyStatesDistinct(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "", " \r\n", "[]", "{\"results\":null}", "{\"results\":[]}" }[scenario];
            var result = await Update(mode);
            Assert.That(result.Item2, Is.Null);
            if (scenario == 3 || scenario == 5) Assert.That(result.Item1, Is.Empty);
            else Assert.That(result.Item1, Is.Null);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidEnvelopesKeepStructuredReadingErrors(int scenario, int mode)
        {
            _handler.Body = new[] { "{}", "{\"results\":{}}", "true", "5", "{", "{\"results\":[5]}", "{\"results\":[]} {}", "{\"results\":[],\"results\":[]}" }[scenario];
            var result = await Update(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpRejectionIsNotAnUpdateResult(int scenario, int mode)
        {
            _handler.Kind = scenario % 4;
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.NotAcceptable, HttpStatusCode.Unauthorized, HttpStatusCode.InternalServerError }[scenario];
            var result = await Update(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.Keys, Is.EquivalentTo(new[] { _handler.Kind == 0 ? "Response" : "ErrorMessageContent" }));
            Assert.That(result.Item2.Messages.Values.Single().Single(), Is.EqualTo(Envelope));
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
            AssertWire();
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task ConfirmedExampleUsesActualMethodAndPrintsOnlyCount(int scenario, int mode)
        {
            _handler.Body = new[] { Contacts, Envelope, "{\"results\":[]}" }[scenario];
            Assert.That(await BatchContactUpdateExample.RunAsync(Arguments(mode)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Returned updated contacts: " + (scenario == 2 ? 0 : 1)));
            AssertWire();
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task ExampleDoesNotClaimMissingResultsOrHttpErrorsAreSuccess(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "{}", "{\"results\":null}", Envelope, "{" }[scenario];
            if (scenario == 3) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await BatchContactUpdateExample.RunAsync(Arguments(mode)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Updated contacts unavailable."));
        }

        [TestCaseSource(nameof(FileCases))]
        public async Task InvalidOrCoercedFileMakesNoRequest(int scenario, int mode)
        {
            var request = (JObject)Parse(Request);
            if (scenario == 0) File.Delete(_requestFile);
            else if (scenario == 1) File.WriteAllText(_requestFile, Request.TrimEnd('}') + ",\"first_name\":\"duplicate\"}");
            else
            {
                if (scenario == 2) request["unknown"] = true;
                if (scenario == 3) request["address_ids"] = new JArray("42");
                if (scenario == 4) request.Remove("cached_lat");
                if (scenario == 5) request["first_name"] = null;
                if (scenario == 6) request["address_custom_data"] = new JObject { ["invalid"] = new JObject() };
                if (scenario == 7) request["address_ids"] = new JArray(0);
                if (scenario == 8) request["address_ids"] = new JArray();
                if (scenario == 9) request.Remove("address_ids");
                File.WriteAllText(_requestFile, request.ToString(Formatting.None));
            }
            Assert.That(await BatchContactUpdateExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The request must contain positive address_ids and exactly match the SDK JSON body; no fields may be dropped or defaulted."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task MissingConfirmationOrInvalidArgumentsMakeNoRequest(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong-command" },
                new[] { "address-book-batch-update", _requestFile },
                new[] { "address-book-batch-update", _requestFile, "--async" },
                new[] { "address-book-batch-update", _requestFile, "--update", "--unknown" }
            }[scenario];
            Assert.That(await BatchContactUpdateExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MissingKeyMakesNoRequest(int mode)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await BatchContactUpdateExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await BatchContactUpdateExample.RunAsync(new[] { "address-book-batch-update", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private string[] Arguments(int mode) => mode == 1
            ? new[] { "address-book-batch-update", _requestFile, "--update", "--async" }
            : new[] { "address-book-batch-update", _requestFile, "--update" };

        private static async Task<Tuple<AddressBookContact[], ResultResponse>> Update(int mode)
        {
            var request = new AddressBookContactMultiple
            {
                AddressIds = new[] { 42L, 9007199254740993L },
                Address1 = "fixture address",
                FirstName = "fixture-updated",
                CachedLat = 0,
                CachedLng = -0.5,
                AddressStopType = "DELIVERY"
            };
            var before = R4MeUtils.SerializeObjectToJson(request);
            Tuple<AddressBookContact[], ResultResponse> result;
            if (mode == 0) result = Tuple.Create(new AddressBookContactsManagerV5("fixture-bearer").BatchUpdateAddressBookContact(request, out var managerError), managerError);
            else if (mode == 1) result = await new AddressBookContactsManagerV5("fixture-bearer").BatchUpdateAddressBookContactAsync(request);
            else if (mode == 2) result = Tuple.Create(new Route4MeManagerV5("fixture-bearer").BatchUpdateAddressBookContact(request, out var facadeError), facadeError);
            else result = await new Route4MeManagerV5("fixture-bearer").BatchUpdateAddressBookContactAsync(request);
            Assert.That(R4MeUtils.SerializeObjectToJson(request), Is.EqualTo(before));
            return result;
        }

        private void AssertContacts(Tuple<AddressBookContact[], ResultResponse> result)
        {
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Has.Length.EqualTo(1));
            Assert.That(result.Item1[0].AddressId, Is.EqualTo(42));
            Assert.That(result.Item1[0].FirstName, Is.EqualTo("fixture-updated"));
            Assert.That(result.Item1[0].CachedLat, Is.Zero);
            Assert.That(result.Item1[0].CachedLng, Is.EqualTo(-0.5));
            Assert.That(result.Item1[0].Schedule, Is.Empty);
            Assert.That(result.Item1[0].ScheduleBlacklist, Is.Empty);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        private static JToken Parse(string text)
        {
            using (var input = new StringReader(text))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                return JToken.ReadFrom(reader);
        }

        private void AssertWire()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/address-book/addresses/batch-update"));
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.ContentType, Is.EqualTo("application/json"));
            Assert.That(JToken.DeepEquals(Parse(_handler.RequestBody), Parse(Request)), Is.True);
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
            public string Body { get; set; } = Envelope;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public string RequestBody { get; private set; }
            public string ContentType { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                RequestBody = await request.Content.ReadAsStringAsync();
                ContentType = request.Content.Headers.ContentType.ToString();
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