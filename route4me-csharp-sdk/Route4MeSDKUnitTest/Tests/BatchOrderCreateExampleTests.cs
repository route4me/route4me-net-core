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
using Route4MeSDKLibrary.DataTypes.V5;
using Route4MeSDKLibrary.DataTypes.V5.Orders;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class BatchOrderCreateExampleTests
    {
        private const string Origin = "https://wh.route4me.com";
        private const string OneOrder = "{\"member_id\":42,\"address_1\":\"synthetic address\",\"address_alias\":\"synthetic alias\",\"is_validated\":false,\"is_pending\":false,\"is_accepted\":false,\"is_started\":false,\"is_completed\":false,\"last_status\":0}";
        private const string Request = "{\"data\":[" + OneOrder + "," + OneOrder + "]}";
        private const string JobId = "00000000-0000-0000-0000-000000000001";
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

        public static IEnumerable<TestCaseData> ResponseCases()
        {
            for (var scenario = 0; scenario < 10; scenario++)
                for (var content = 0; content < 4; content++)
                    for (var mode = 0; mode < 2; mode++)
                        yield return new TestCaseData(scenario, content, mode).SetName($"Response_{scenario}_{content}_{mode}");
        }

        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 7);
        public static IEnumerable<TestCaseData> InputCases() => Cases("Input", 4);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 20);
        private static IEnumerable<TestCaseData> Cases(string name, int count)
        {
            for (var scenario = 0; scenario < count; scenario++)
                for (var mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode).SetName($"{name}_{scenario}_{mode}");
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
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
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
                    var client = _cache[Origin];
                    _cache.Remove(Origin);
                    if (_previousClient != null) _cache.Add(Origin, _previousClient);
                    Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                    if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                }
                foreach (var response in _handler.Responses) response.Dispose();
                _handler.Dispose();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
                Console.SetOut(_previousOutput);
                _output.Dispose();
                File.Delete(_requestFile);
                Route4MeConfig.RetryCount = _previousRetry;
                Route4MeConfig.EnableCircuitBreaker = _previousCircuit;
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
        }

        [TestCaseSource(nameof(ResponseCases))]
        public async Task ExistingPublicMethodsReadTypedAcknowledgments(int scenario, int content, int mode)
        {
            _handler.Kind = content;
            SetResponse(scenario);
            var request = R4MeUtils.ReadObjectNew<BatchCreateOrdersRequest>(Request);
            var before = R4MeUtils.SerializeObjectToJson(request);
            var items = request.Data;
            var manager = new OrderManagerV5("fixture-bearer");
            Tuple<AsyncStatusResponse, ResultResponse> result;
            if (mode == 1) result = await manager.BatchCreateOrdersAsync(request);
            else result = Tuple.Create(manager.BatchCreateOrders(request, out var error), error);
            Assert.That(R4MeUtils.SerializeObjectToJson(request), Is.EqualTo(before));
            Assert.That(request.Data, Is.SameAs(items));
            AssertWire(Request);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
            if (scenario == 6 || scenario == 7)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Not.Null);
                Assert.That(result.Item2.Status, Is.False);
                Assert.That(result.Item2.Messages, Is.Not.Empty);
            }
            else
            {
                Assert.That(result.Item2, Is.Null);
                if (scenario == 4 || scenario == 5) Assert.That(result.Item1, Is.Null);
                else
                {
                    Assert.That(result.Item1, Is.TypeOf<AsyncStatusResponse>());
                    Assert.That(result.Item1.Status, Is.EqualTo(scenario != 2 && scenario != 8));
                    Assert.That(result.Item1.Async, Is.EqualTo(scenario == 1 || scenario == 2 || scenario == 3));
                }
            }
            Assert.That(typeof(AsyncStatusResponse).GetProperties().Select(property => property.Name), Is.EquivalentTo(new[] { "Status", "Async" }));
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task ExampleReportsAcknowledgmentWithoutCompletion(int scenario, int mode)
        {
            SetResponse(new[] { 0, 1, 2, 3, 4, 7, 6 }[scenario]);
            var code = await BatchOrderCreateExample.RunAsync(Arguments(mode));
            Assert.That(code, Is.EqualTo(scenario == 0 || scenario == 1 || scenario == 3 ? 0 : 1));
            AssertWire(Request);
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
            var output = _output.ToString();
            Assert.That(output, Does.Not.Contain("synthetic address").And.Not.Contain("synthetic alias").And.Not.Contain("fixture-bearer").And.Not.Contain(JobId));
            Assert.That(output.ToLowerInvariant(), Does.Contain("completion is not verified"));
            if (code == 0)
            {
                Assert.That(output, Does.Contain("Acknowledged order request count: 2"));
                Assert.That(output, Does.Contain("Async processing: " + (scenario == 0 ? "false" : "true")));
            }
            else Assert.That(output, Does.Contain("acknowledgment unavailable"));
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task PartialUpdateWireIncludesUnrequestedDefaults(int mode)
        {
            // Characterize why a first-name-only update example is unsafe with this existing DTO.
            // These extra values are observed legacy behavior, not the desired partial-update contract.
            var data = new Order { FirstName = "synthetic replacement" };
            var ids = new[] { "synthetic-order-one", "synthetic-order-two" };
            var request = new BatchUpdateOrdersRequest { OrderIds = ids, Data = data };
            var before = R4MeUtils.SerializeObjectToJson(request);
            _handler.Body = "[{\"order_id\":\"synthetic-order-one\",\"first_name\":\"synthetic replacement\"}]";
            var manager = new OrderManagerV5("fixture-bearer");
            Tuple<Order[], ResultResponse> result;
            if (mode == 1) result = await manager.BatchUpdateAsync(request);
            else result = Tuple.Create(manager.BatchUpdate(request, out var error), error);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Has.Length.EqualTo(1));
            Assert.That(result.Item1[0].FirstName, Is.EqualTo("synthetic replacement"));
            Assert.That(request.OrderIds, Is.SameAs(ids));
            Assert.That(request.Data, Is.SameAs(data));
            Assert.That(R4MeUtils.SerializeObjectToJson(request), Is.EqualTo(before));
            var expected = "{\"order_ids\":[\"synthetic-order-one\",\"synthetic-order-two\"],\"data\":{\"first_name\":\"synthetic replacement\",\"member_id\":0,\"is_validated\":false,\"is_pending\":false,\"is_accepted\":false,\"is_started\":false,\"is_completed\":false,\"last_status\":0}}";
            AssertWire(expected, "batch-update");
            Assert.That(_handler.Responses.Single().DisposeCalls, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(InputCases))]
        public async Task ExamplePreservesExplicitOrderInput(int scenario, int mode)
        {
            var supplied = (JObject)Parse(Request);
            if (scenario == 1) ((JArray)supplied["data"]).RemoveAt(1);
            if (scenario == 2) supplied["data"][0]["address_alias"] = "quoted\"\\line\n東京";
            if (scenario == 3) supplied["data"][0]["first_name"] = "2026-03-04T12:30:40.1234567+05:30";
            var json = supplied.ToString(Formatting.None);
            File.WriteAllText(_requestFile, json);
            Assert.That(await BatchOrderCreateExample.RunAsync(Arguments(mode)), Is.Zero);
            AssertWire(json);
            Assert.That(File.ReadAllText(_requestFile), Is.EqualTo(json));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidInputMakesNoRequest(int scenario, int mode)
        {
            var supplied = (JObject)Parse(Request);
            switch (scenario)
            {
                case 0: supplied.Remove("data"); break;
                case 1: supplied["data"] = null; break;
                case 2: supplied["data"] = new JArray(); break;
                case 3: supplied["data"][0] = null; break;
                case 4: ((JObject)supplied["data"][0]).Remove("member_id"); break;
                case 5: supplied["data"][0]["order_id"] = "assigned-id"; break;
                case 6: supplied["data"][0]["order_uuid"] = "assigned-uuid"; break;
                case 7: supplied["data"][0]["address_1"] = " "; break;
                case 8: supplied["data"][0]["address_alias"] = null; break;
                case 9: supplied["data"][0]["unknown"] = "sensitive fixture"; break;
                case 10: supplied["organization_api_key"] = "sensitive fixture"; break;
                case 11: supplied["ORGANIZATION_API_KEY"] = "sensitive fixture"; break;
                case 12: supplied["data"][0]["address_1"] = 42; break;
                case 13: supplied["data"][0]["order_id"] = null; break;
            }
            var json = supplied.ToString(Formatting.None);
            if (scenario == 14) json = "{";
            if (scenario == 15) json = "[]";
            if (scenario == 16) json += " {}";
            if (scenario == 17) json = "{\"data\":[],\"data\":[" + OneOrder + "]}";
            if (scenario == 18) json = "{\"data\":[{\"order_id\":null,\"order_uuid\":null,\"address_1\":\"first\",\"address_1\":\"second\",\"address_alias\":\"alias\"}]}";
            if (scenario == 19) File.Delete(_requestFile);
            else File.WriteAllText(_requestFile, json);
            Assert.That(await BatchOrderCreateExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("sensitive fixture").And.Not.Contain(_requestFile).And.Not.Contain("fixture-bearer"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task ArgumentsMustSelectAndConfirmCreation(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong-command" },
                new[] { "orders-batch-create", _requestFile },
                new[] { "orders-batch-create", _requestFile, "--async" },
                new[] { "orders-batch-create", _requestFile, "--create", "--unknown" },
                new[] { "orders-batch-create", "--unknown", "--create" },
                new[] { "orders-batch-create", _requestFile, "--create", "--async", "extra" }
            }[scenario];
            Assert.That(await BatchOrderCreateExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MissingKeyMakesNoRequest(int mode)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await BatchOrderCreateExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await BatchOrderCreateExample.RunAsync(new[] { "orders-batch-create", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private void SetResponse(int scenario)
        {
            _handler.Status = scenario == 3 || scenario == 4 ? HttpStatusCode.Accepted : scenario == 7 ? HttpStatusCode.BadRequest : HttpStatusCode.OK;
            _handler.Location = scenario == 3 || scenario == 4 ? new Uri(Origin + "/jobs/" + JobId) : null;
            _handler.Body = new[]
            {
                "{\"status\":true,\"async\":false}", "{\"status\":true,\"async\":true}",
                "{\"status\":false,\"async\":true}", "{\"status\":true,\"async\":true}",
                "", "null", "{", "{\"status\":true,\"async\":true}", "{}", "true"
            }[scenario];
        }

        private string[] Arguments(int mode) => mode == 1
            ? new[] { "orders-batch-create", _requestFile, "--create", "--async" }
            : new[] { "orders-batch-create", _requestFile, "--create" };

        private static JToken Parse(string text)
        {
            using (var input = new StringReader(text))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                return JToken.ReadFrom(reader);
        }

        private void AssertWire(string expectedBody, string operation = "batch-create")
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(Origin + "/modules/api/v5.0/orders-platform/" + operation));
            Assert.That(_handler.Uri.Fragment, Is.Empty);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.ContentType, Is.EqualTo("application/json"));
            Assert.That(JToken.DeepEquals(Parse(_handler.RequestBody), Parse(expectedBody)), Is.True, "Synthetic serialized body: " + _handler.RequestBody);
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
            public string Body { get; set; } = "{\"status\":true,\"async\":false}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public Uri Location { get; set; }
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
                Assert.That(Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                RequestBody = await request.Content.ReadAsStringAsync();
                ContentType = request.Content.Headers.ContentType.ToString();
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = Kind == 0 ? new StreamContent(new MemoryStream(bytes))
                    : Kind == 1 ? new HttpConnectionResponseContent(bytes) : Kind == 2 ? new StringContent(Body) : new ByteArrayContent(bytes);
                var response = new ObservedResponse(Status) { Content = content };
                response.Headers.Location = Location;
                Responses.Add(response);
                return response;
            }
        }
    }
}