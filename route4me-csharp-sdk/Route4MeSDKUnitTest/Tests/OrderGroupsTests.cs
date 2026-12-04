using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Orders;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderGroupsTests
    {
        private const string Payload = "{\"data\":{\"items\":[{\"group_id\":9007199254740993,\"group_value\":\"2026-01-01T12:00:00.000Z\",\"unknown\":{\"text\":\"private 雪 +&\",\"values\":[null,false,0,1.25,{\"date\":\"2026-01-01\"}]}},null,\"opaque\"],\"extra\":true},\"outside\":{\"untouched\":false}}";
        private static readonly string[] Missing = { "{}", "{\"data\":null}", "{\"data\":{}}", "{\"data\":{\"items\":null}}", "{\"data\":{\"items\":[]}}" };
        private static readonly string[] Invalid = { "null", "[]", "true", "0", "\"text\"", "", "{", "{\"data\":[]}", "{\"data\":{\"items\":{}}}", "{} {}", "{\"data\":{\"items\":[]},\"data\":{}}" };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.OrderGroups).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4);
        public static IEnumerable<TestCaseData> RequestCases() => Cases("Request", 3);
        public static IEnumerable<TestCaseData> MissingCases() => Cases("Missing", 5);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 11);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 4);
        public static IEnumerable<TestCaseData> OwnershipCases() => Cases("Ownership", 4);
        public static IEnumerable<TestCaseData> InputCases() => Cases("Input", 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 3);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 6);

        private static IEnumerable<TestCaseData> Cases(string name, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode == 1).SetName($"{name}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "fixture-bearer");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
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
            // The existing POST helper owns response lifetime behavior; clean up fixture responses here.
            foreach (var response in _handler.Responses) response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task PreservesOpaqueJsonAndSendsTheExactRequest(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            _handler.Body = Payload;
            var filters = Filters();
            var previous = CultureInfo.CurrentCulture;
            Tuple<JObject, ResultResponse> result;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                result = await Read(asynchronous, filters);
            }
            finally { CultureInfo.CurrentCulture = previous; }
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(result.Item1, ReadJson(Payload)), Is.True);
            var first = result.Item1["data"]["items"][0];
            Assert.That(first["group_id"].Value<long>(), Is.EqualTo(9007199254740993L));
            Assert.That(first["group_value"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(first["group_value"].Value<string>(), Is.EqualTo("2026-01-01T12:00:00.000Z"));
            Assert.That(filters.ScheduledForRange, Is.EqualTo(new[] { "2026-01-01", "2026-01-31" }));
            Assert.That(filters.Statuses, Is.EqualTo(new long[] { 15, 0 }));
            AssertWire(filters);
        }

        [TestCaseSource(nameof(RequestCases))]
        public async Task SendsExplicitFilterArraysWithoutInventedDefaults(int scenario, bool asynchronous)
        {
            var filters = scenario == 0 ? new OrderGroupFilters
            {
                ScheduledForRange = Array.Empty<string>(),
                Statuses = Array.Empty<long>()
            } : scenario == 1 ? new OrderGroupFilters
            {
                ScheduledForRange = new[] { "2026-02-01", "2026-01-01", "2026-01-01" },
                Statuses = new long[] { 15, 15, -1 }
            } : new OrderGroupFilters
            {
                ScheduledForRange = new[] { "2024-02-29" },
                Statuses = new[] { long.MinValue, long.MaxValue }
            };
            var result = await Read(asynchronous, filters);
            Assert.That(result.Item2, Is.Null);
            AssertWire(filters);
        }

        [TestCaseSource(nameof(MissingCases))]
        public async Task MissingNullAndEmptyRemainDistinct(int scenario, bool asynchronous)
        {
            _handler.Body = Missing[scenario];
            var result = await Read(asynchronous, Filters());
            Assert.That(result.Item2, Is.Null);
            Assert.That(JToken.DeepEquals(result.Item1, ReadJson(Missing[scenario])), Is.True);
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidSuccessBodiesProduceReadingErrors(int scenario, bool asynchronous)
        {
            _handler.Body = Invalid[scenario];
            var result = await Read(asynchronous, Filters());
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.Keys, Is.EqualTo(new[] { "Error" }));
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpFailuresDoNotReturnSuccessfulItems(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, (HttpStatusCode)422 }[scenario];
            _handler.Body = Payload;
            var result = await Read(asynchronous, Filters());
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            var key = scenario == 0 ? "Response" : "ErrorMessageContent";
            Assert.That(result.Item2.Messages[key], Is.EqualTo(new[] { Payload }));
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(OwnershipCases))]
        public async Task ResponseOwnershipMatchesTheExistingPostHelper(int scenario, bool asynchronous)
        {
            _handler.Kind = scenario;
            var baseline = await new BaseProbe().Read(asynchronous);
            var originalResponse = _handler.Responses.Last();
            var result = await Read(asynchronous, Filters());
            Assert.That(baseline.Item2, Is.Null);
            Assert.That(result.Item2, Is.Null);
            Assert.That(_handler.Responses.Last().DisposeCalls, Is.EqualTo(originalResponse.DisposeCalls));
        }

        [TestCaseSource(nameof(InputCases))]
        public void RejectsInvalidLocalInputsBeforeTransport(int scenario, bool asynchronous)
        {
            var filters = scenario == 0 ? null : Filters();
            if (scenario == 1) filters.ScheduledForRange = null;
            if (scenario == 2) filters.Statuses = null;
            if (scenario == 3) filters.ScheduledForRange = new[] { "2026-02-30" };
            Assert.ThrowsAsync(scenario == 0 ? typeof(ArgumentNullException) : typeof(ArgumentException), async () => await Read(asynchronous, filters));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task ExamplePrintsOnlyReturnedObjectCounts(int scenario, bool asynchronous)
        {
            _handler.Body = scenario == 0 ? "{\"data\":{\"items\":[{\"group_value\":\"private\"}]}}"
                : scenario == 1 ? "{\"data\":{\"items\":[{},{}]}}" : "{\"data\":{\"items\":[]}}";
            Assert.That(await OrderGroupsExample.RunAsync(Arguments(asynchronous)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Returned grouping entries: " + (scenario == 0 ? 1 : scenario == 1 ? 2 : 0)));
            AssertWire(Filters());
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task ExampleDoesNotReportMissingOrRejectedResultsAsEmpty(int scenario, bool asynchronous)
        {
            _handler.Body = new[] { "{}", "{\"data\":{\"items\":null}}", "{\"data\":{\"items\":[null]}}", "{\"data\":{\"items\":[1]}}", "{\"data\":{\"items\":[]}}", "{" }[scenario];
            if (scenario == 4) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await OrderGroupsExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The order grouping result is unavailable."));
            Assert.That(_handler.Count, Is.EqualTo(1));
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
        public async Task ArgumentsMakeNoRequest(int scenario)
        {
            var args = new[]
            {
                null, Array.Empty<string>(), new[] { "wrong", "2026-01-01", "2026-01-31", "15" },
                new[] { "order-groups", "2026-02-30", "2026-03-01", "15" },
                new[] { "order-groups", "2026-02-01", "2026-01-01", "15" },
                new[] { "order-groups", "2026-01-01", "2026-01-31" },
                new[] { "order-groups", "2026-01-01", "2026-01-31", "9223372036854775808" },
                new[] { "order-groups", "2026-01-01", "2026-01-31", "15", "--async", "--async" },
                new[] { "order-groups", "2026-01-01", "2026-01-31", "--api-key", "private-key" },
                new[] { "order-groups", "--help", "--async" }
            }[scenario];
            Assert.That(await OrderGroupsExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("private-key"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingKeyMakesNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await OrderGroupsExample.RunAsync(Arguments(asynchronous)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpMakesNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await OrderGroupsExample.RunAsync(new[] { "order-groups", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(bool asynchronous)
        {
            var args = new[] { "order-groups", "2026-01-01", "2026-01-31", "15", "0" };
            return asynchronous ? args.Concat(new[] { "--async" }).ToArray() : args;
        }

        private static OrderGroupFilters Filters() => new OrderGroupFilters
        {
            ScheduledForRange = new[] { "2026-01-01", "2026-01-31" },
            Statuses = new long[] { 15, 0 }
        };

        private static async Task<Tuple<JObject, ResultResponse>> Read(bool asynchronous, OrderGroupFilters filters)
        {
            var manager = new OrderManagerV5("fixture-bearer");
            if (asynchronous) return await manager.GetOrderGroupsAsync(filters);
            return Tuple.Create(manager.GetOrderGroups(filters, out var error), error);
        }

        private static JToken ReadJson(string value)
        {
            using (var input = new StringReader(value))
            using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                return JToken.ReadFrom(reader);
        }

        private void AssertWire(OrderGroupFilters filters)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/orders/aggregation/combined"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var expected = new JObject
            {
                ["filters"] = new JObject
                {
                    ["scheduled_for_range"] = new JArray(filters.ScheduledForRange),
                    ["statuses"] = new JArray(filters.Statuses)
                }
            };
            Assert.That(JToken.DeepEquals(ReadJson(_handler.RequestBody), expected), Is.True);
        }

        private sealed class BaseProbe : Route4MeManagerBase
        {
            public BaseProbe() : base("fixture-bearer") { }

            public async Task<Tuple<string, ResultResponse>> Read(bool asynchronous)
            {
                if (asynchronous)
                {
                    var result = await GetJsonObjectFromAPIAsync<string>(new GenericParameters(), R4MEInfrastructureSettingsV5.OrderGroups, HttpMethodType.Post, null, false, true);
                    return Tuple.Create(result.Item1, result.Item2);
                }
                return Tuple.Create(GetJsonObjectFromAPI<string>(new GenericParameters(), R4MEInfrastructureSettingsV5.OrderGroups, HttpMethodType.Post, null, true, false, out var error), error);
            }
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
            public string Body { get; set; } = "{\"data\":{\"items\":[]}}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                RequestBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content.Headers.ContentType?.MediaType;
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