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

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.AuthHistory;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AuthHistoryConfigurationTests
    {
        private const string Payload = "{\"api_capabilities\":{\"sortable_fields\":[\"private-field\",\"field_東京\"],\"filterable_fields\":[\"private-filter\"],\"search\":false},\"api_preferences\":{\"force_server_side_search\":true,\"partial_load\":false,\"simple_pagination\":true}}";
        private static readonly string[] Shapes =
        {
            "null", "{}", "{\"api_capabilities\":null,\"api_preferences\":null}",
            "{\"api_capabilities\":{}}", "{\"api_preferences\":{}}",
            "{\"api_capabilities\":{},\"api_preferences\":{}}",
            "{\"api_capabilities\":{\"sortable_fields\":[],\"filterable_fields\":[]},\"api_preferences\":{}}",
            "{\"api_capabilities\":{\"sortable_fields\":null,\"filterable_fields\":null,\"search\":null},\"api_preferences\":{\"force_server_side_search\":null,\"partial_load\":null,\"simple_pagination\":null}}",
            "{\"api_capabilities\":{\"sortable_fields\":[null,\"\",\"same\",\"same\"]},\"api_preferences\":{}}",
            "{\"api_capabilities\":{\"filterable_fields\":[\"punctuation.field\",\"2026-12-03T12:00:00Z\"]},\"api_preferences\":{}}",
            "{\"api_capabilities\":{\"search\":false,\"future\":{}},\"api_preferences\":{\"partial_load\":false},\"future\":[1]}",
            "{\"api_capabilities\":{\"search\":true},\"api_preferences\":{\"simple_pagination\":true}}"
        };
        private static readonly string[] InvalidBodies =
        {
            "", "{", "{\"api_capabilities\":{\"search\":\"not-a-boolean\"}}",
            "{\"api_preferences\":{\"partial_load\":{}}}", "{\"api_capabilities\":{\"sortable_fields\":1}}"
        };
        private static readonly string[][] InvalidArguments =
        {
            null, Array.Empty<string>(), new[] { "different-command" }, new[] { "auth-history-config", "--unknown" },
            new[] { "auth-history-config", "--async", "--async" }, new[] { "auth-history-config", "--help", "--async" },
            new[] { "auth-history-config", "--api-key", "private-key" }, new[] { "auth-history-config", "" }
        };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.AuthHistoryApiConfig).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> Contents() => Cases("Content", 3);
        public static IEnumerable<TestCaseData> Flags() => Cases("Flags", 16);
        public static IEnumerable<TestCaseData> ShapeCases() => Cases("Shape", 12);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 5);
        public static IEnumerable<TestCaseData> Errors() => Cases("HttpError", 3);
        public static IEnumerable<TestCaseData> Examples() => Cases("Example", 4);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 5);
        public static IEnumerable<TestCaseData> ArgumentCases()
        {
            for (int scenario = 0; scenario < InvalidArguments.Length; scenario++)
                yield return new TestCaseData(scenario).SetName($"Arguments_{scenario}");
        }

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
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }
            if (_handler.Response != null && _handler.Response.DisposeCalls == 0) _handler.Response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCaseSource(nameof(Contents))]
        public async Task ReadsExactConfigurationAcrossContentImplementations(int scenario, bool asynchronous)
        {
            _handler.ContentShape = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ApiCapabilities.SortableFields, Is.EqualTo(new[] { "private-field", "field_東京" }));
            Assert.That(result.Item1.ApiCapabilities.FilterableFields, Is.EqualTo(new[] { "private-filter" }));
            Assert.That(result.Item1.ApiCapabilities.Search, Is.False);
            Assert.That(result.Item1.ApiPreferences.ForceServerSideSearch, Is.True);
            Assert.That(result.Item1.ApiPreferences.PartialLoad, Is.False);
            Assert.That(result.Item1.ApiPreferences.SimplePagination, Is.True);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(Flags))]
        public async Task EveryBooleanCombinationRetainsFalseAndTrue(int scenario, bool asynchronous)
        {
            var expected = Enumerable.Range(0, 4).Select(bit => (scenario & (1 << bit)) != 0).ToArray();
            var body = JObject.Parse(Payload);
            body["api_capabilities"]["search"] = expected[0];
            body["api_preferences"]["force_server_side_search"] = expected[1];
            body["api_preferences"]["partial_load"] = expected[2];
            body["api_preferences"]["simple_pagination"] = expected[3];
            _handler.Body = body.ToString();
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            Assert.That(new[] { result.Item1.ApiCapabilities.Search, result.Item1.ApiPreferences.ForceServerSideSearch, result.Item1.ApiPreferences.PartialLoad, result.Item1.ApiPreferences.SimplePagination }, Is.EqualTo(expected.Select(value => (bool?)value)));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(ShapeCases))]
        public async Task PreservesMissingNullEmptyAndFutureFields(int scenario, bool asynchronous)
        {
            _handler.Body = Shapes[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            if (scenario == 0) Assert.That(result.Item1, Is.Null);
            else
            {
                var capabilities = result.Item1.ApiCapabilities;
                var preferences = result.Item1.ApiPreferences;
                if (scenario == 1 || scenario == 2 || scenario == 4) Assert.That(capabilities, Is.Null);
                else
                {
                    Assert.That(capabilities, Is.Not.Null);
                    if (scenario == 6) Assert.That(capabilities.SortableFields, Is.Empty);
                    else if (scenario == 8) Assert.That(capabilities.SortableFields, Is.EqualTo(new[] { null, "", "same", "same" }));
                    else Assert.That(capabilities.SortableFields, Is.Null);
                    if (scenario == 6) Assert.That(capabilities.FilterableFields, Is.Empty);
                    else if (scenario == 9) Assert.That(capabilities.FilterableFields, Is.EqualTo(new[] { "punctuation.field", "2026-12-03T12:00:00Z" }));
                    else Assert.That(capabilities.FilterableFields, Is.Null);
                    Assert.That(capabilities.Search, Is.EqualTo(scenario == 10 ? (bool?)false : scenario == 11 ? true : null));
                }
                if (scenario <= 3) Assert.That(preferences, Is.Null);
                else
                {
                    Assert.That(preferences, Is.Not.Null);
                    Assert.That(preferences.ForceServerSideSearch, Is.Null);
                    Assert.That(preferences.PartialLoad, Is.EqualTo(scenario == 10 ? (bool?)false : null));
                    Assert.That(preferences.SimplePagination, Is.EqualTo(scenario == 11 ? (bool?)true : null));
                }
            }
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidBodiesReturnExistingParsingErrorAndReleaseOwner(int scenario, bool asynchronous)
        {
            _handler.Body = InvalidBodies[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages, Is.Not.Empty);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(Errors))]
        public async Task FailedHttpStatusCannotReturnConfiguration(int scenario, bool asynchronous)
        {
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotAcceptable }[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages, Is.Not.Empty);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(Examples))]
        public async Task ExamplePrintsOnlyCountsAndConfigurationFlags(int scenario, bool asynchronous)
        {
            _handler.Body = scenario == 0 ? Payload : Shapes[scenario == 1 ? 5 : scenario == 2 ? 6 : 7];
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                Assert.That(await AuthHistoryConfigurationExample.RunAsync(ExampleArgs(asynchronous)), Is.Zero);
            }
            finally { CultureInfo.CurrentCulture = previousCulture; }
            var expected = scenario == 0
                ? new[] { "Sortable fields: 2", "Filterable fields: 1", "Search supported: no", "Server-side search required: yes", "Partial loading: no", "Simple pagination: yes" }
                : new[] { "Sortable fields: " + (scenario == 2 ? "0" : "unspecified"), "Filterable fields: " + (scenario == 2 ? "0" : "unspecified"), "Search supported: unspecified", "Server-side search required: unspecified", "Partial loading: unspecified", "Simple pagination: unspecified" };
            Assert.That(_output.ToString().Trim(), Is.EqualTo(string.Join(Environment.NewLine, expected)));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task ExampleReportsUnavailableWithoutRawResponse(int scenario, bool asynchronous)
        {
            _handler.Body = scenario < 3 ? Shapes[scenario] : scenario == 3 ? "{" : Payload;
            if (scenario == 4) _handler.Status = HttpStatusCode.Forbidden;
            Assert.That(await AuthHistoryConfigurationExample.RunAsync(ExampleArgs(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The request did not return an available authentication-history configuration."));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(ArgumentCases))]
        public async Task InvalidArgumentsMakeNoRequest(int scenario)
        {
            Assert.That(await AuthHistoryConfigurationExample.RunAsync(InvalidArguments[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Not.Contain("private-key"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingKeyMakesNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AuthHistoryConfigurationExample.RunAsync(ExampleArgs(asynchronous)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpMakesNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AuthHistoryConfigurationExample.RunAsync(new[] { "auth-history-config", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("--async"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ModelSerializationRetainsFalseAndUsesMappedNames(bool flag)
        {
            var configuration = new AuthHistoryConfigurationResponse
            {
                ApiCapabilities = new AuthHistoryCapabilities { SortableFields = Array.Empty<string>(), Search = flag },
                ApiPreferences = new AuthHistoryPreferences { ForceServerSideSearch = flag, PartialLoad = flag, SimplePagination = flag }
            };
            var json = JObject.Parse(R4MeUtils.SerializeObjectToJson(configuration));
            Assert.That((bool)json["api_capabilities"]["search"], Is.EqualTo(flag));
            Assert.That((bool)json["api_preferences"]["force_server_side_search"], Is.EqualTo(flag));
            Assert.That((bool)json["api_preferences"]["partial_load"], Is.EqualTo(flag));
            Assert.That((bool)json["api_preferences"]["simple_pagination"], Is.EqualTo(flag));
            Assert.That(json["api_capabilities"]["sortable_fields"], Is.TypeOf<JArray>().And.Empty);
            Assert.That(json["api_capabilities"]["filterable_fields"], Is.Null);
            Assert.That(json["ApiCapabilities"], Is.Null);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] ExampleArgs(bool asynchronous) => asynchronous ? new[] { "auth-history-config", "--async" } : new[] { "auth-history-config" };

        private static async Task<Tuple<AuthHistoryConfigurationResponse, ResultResponse>> Read(bool asynchronous)
        {
            var manager = new AuthHistoryManagerV5("fixture-bearer");
            if (asynchronous) return await manager.GetApiConfigurationAsync();
            var result = manager.GetApiConfiguration(out var error);
            return Tuple.Create(result, error);
        }

        private void AssertRequestAndDisposal()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/auth-history/apiconf"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.Empty);
            Assert.That(query[null], Is.Null.Or.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.RequestHasContent, Is.False);
            Assert.That(_handler.Response.DisposeCalls, Is.EqualTo(1));
            Assert.That(_handler.ContentProbe.DisposeCalls, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("private-field").And.Not.Contain("private-filter").And.Not.Contain("fixture-bearer").And.Not.Contain("field_東京"));
        }

        private interface IContentProbe
        {
            int DisposeCalls { get; }
        }

        private sealed class ObservedStringContent : StringContent, IContentProbe
        {
            public ObservedStringContent(string body) : base(body, Encoding.UTF8, "application/json") { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class ObservedByteContent : ByteArrayContent, IContentProbe
        {
            public ObservedByteContent(byte[] body) : base(body) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class ObservedStreamContent : StreamContent, IContentProbe
        {
            public ObservedStreamContent(byte[] body) : base(new MemoryStream(body)) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = Payload;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int ContentShape { get; set; }
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool RequestHasContent { get; private set; }
            public ObservedResponse Response { get; private set; }
            public IContentProbe ContentProbe { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                RequestHasContent = request.Content != null;
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = ContentShape == 0 ? (HttpContent)new ObservedStringContent(Body)
                    : ContentShape == 1 ? new ObservedByteContent(bytes) : new ObservedStreamContent(bytes);
                ContentProbe = (IContentProbe)content;
                Response = new ObservedResponse(Status) { Content = content, RequestMessage = request };
                return Task.FromResult<HttpResponseMessage>(Response);
            }
        }
    }
}