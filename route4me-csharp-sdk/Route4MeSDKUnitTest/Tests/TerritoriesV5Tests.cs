using System;
using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Territories;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Territories;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TerritoriesV5Tests
    {
        private const string Payload = "{\"results\":[{\"territory_id\":\"fixture-id\",\"territory_name\":\"Test territory\",\"territory_color\":\"00aaff\",\"member_id\":9007199254740993,\"territory\":{\"type\":\"circle\",\"data\":[\"0,0\",\"1000\"]},\"addresses\":[0,9007199254740993],\"addresses_count\":9007199254740993,\"orders\":[9223372036854775807],\"orders_count\":0},{\"territory_id\":\"zero\",\"member_id\":0,\"addresses\":[],\"addresses_count\":0},{\"territory_id\":\"omitted\"}]}";
        private static readonly string Origin = new Uri(R4MEInfrastructureSettingsV5.Territories).GetLeftPart(UriPartial.Authority);
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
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
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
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
                var testClient = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyFiltersAreOmitted(int scenario)
        {
            var response = await Read(scenario % 2 != 0, scenario < 2 ? null : new TerritoriesQuery());
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Results, Has.Length.EqualTo(3));
            Assert.That(ReadNamedQuery().Count, Is.Zero);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task AllFiltersUseInvariantValues(int scenario)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(scenario < 2 ? "en-US" : "fr-FR");
                var request = new TerritoriesQuery
                {
                    Latitude = 1.25,
                    Longitude = -2.5,
                    Date = "2026-01-01 + marker&x=y",
                    Addresses = true,
                    Orders = false,
                    ScheduledStart = "2026-01-01T00:00:00+01:00",
                    ScheduledEnd = "2026-01-02",
                    AddressesCount = false,
                    OrdersCount = true
                };
                var response = await Read(scenario % 2 != 0, request);
                Assert.That(response.Item2, Is.Null);
                var query = ReadNamedQuery();
                Assert.That(query.Count, Is.EqualTo(9));
                Assert.That(query["lat"], Is.EqualTo("1.25"));
                Assert.That(query["lng"], Is.EqualTo("-2.5"));
                Assert.That(query["date"], Is.EqualTo(request.Date));
                Assert.That(query["addresses"], Is.EqualTo("true"));
                Assert.That(query["orders"], Is.EqualTo("false"));
                Assert.That(query["scheduled_start"], Is.EqualTo(request.ScheduledStart));
                Assert.That(query["scheduled_end"], Is.EqualTo(request.ScheduledEnd));
                Assert.That(query["addresses_count"], Is.EqualTo("false"));
                Assert.That(query["orders_count"], Is.EqualTo("true"));
                Assert.That(request.Latitude, Is.EqualTo(1.25));
                Assert.That(request.Orders, Is.False);
                AssertRequest();
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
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
        [TestCase(16)]
        [TestCase(17)]
        public async Task EachOptionalFilterRetainsItsExplicitValue(int scenario)
        {
            var requests = new[]
            {
                new TerritoriesQuery { Latitude = 0 },
                new TerritoriesQuery { Longitude = 0 },
                new TerritoriesQuery { Date = "2026-01-01" },
                new TerritoriesQuery { Addresses = false },
                new TerritoriesQuery { Orders = false },
                new TerritoriesQuery { ScheduledStart = "2026-01-02" },
                new TerritoriesQuery { ScheduledEnd = "2026-01-03" },
                new TerritoriesQuery { AddressesCount = false },
                new TerritoriesQuery { OrdersCount = false }
            };
            var names = new[] { "lat", "lng", "date", "addresses", "orders", "scheduled_start", "scheduled_end", "addresses_count", "orders_count" };
            var values = new[] { "0", "0", "2026-01-01", "false", "false", "2026-01-02", "2026-01-03", "false", "false" };
            int index = scenario / 2;
            var response = await Read(scenario % 2 != 0, requests[index]);
            Assert.That(response.Item2, Is.Null);
            var query = ReadNamedQuery();
            Assert.That(query.Count, Is.EqualTo(1));
            Assert.That(query[names[index]], Is.EqualTo(values[index]));
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task TypedResponsePreservesShapePrecisionAndAbsentValues(int scenario)
        {
            var response = await Read(scenario != 0, null);
            Assert.That(response.Item2, Is.Null);
            var items = response.Item1.Results;
            Assert.That(items, Has.Length.EqualTo(3));
            Assert.That(items[0].TerritoryId, Is.EqualTo("fixture-id"));
            Assert.That(items[0].TerritoryName, Is.EqualTo("Test territory"));
            Assert.That(items[0].TerritoryColor, Is.EqualTo("00aaff"));
            Assert.That(items[0].MemberId, Is.EqualTo(9007199254740993L));
            Assert.That(items[0].Territory, Is.TypeOf<Territory>());
            Assert.That(items[0].Territory.Type, Is.EqualTo("circle"));
            Assert.That(items[0].Territory.Data, Is.EqualTo(new[] { "0,0", "1000" }));
            Assert.That(items[0].Addresses, Is.EqualTo(new[] { 0L, 9007199254740993L }));
            Assert.That(items[0].AddressesCount, Is.EqualTo(9007199254740993L));
            Assert.That(items[0].Orders, Is.EqualTo(new[] { long.MaxValue }));
            Assert.That(items[0].OrdersCount, Is.Zero);
            Assert.That(items[1].MemberId, Is.Zero);
            Assert.That(items[1].AddressesCount, Is.Zero);
            Assert.That(items[1].Addresses, Is.Empty);
            Assert.That(items[1].Orders, Is.Null);
            Assert.That(items[1].OrdersCount, Is.Null);
            Assert.That(items[2].MemberId, Is.Null);
            Assert.That(items[2].AddressesCount, Is.Null);
            Assert.That(items[2].OrdersCount, Is.Null);
            Assert.That(items[2].Territory, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task EmptyAndNullCollectionsKeepTheirShape(int scenario)
        {
            var bodies = new[] { "{\"results\":[]}", "{\"results\":null}", "{}", "null" };
            _handler.Body = bodies[scenario / 2];
            var response = await Read(scenario % 2 != 0, null);
            Assert.That(response.Item2, Is.Null);
            if (scenario < 2) Assert.That(response.Item1.Results, Is.Empty);
            else if (scenario < 6) Assert.That(response.Item1.Results, Is.Null);
            else Assert.That(response.Item1, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task MalformedResponsesReturnTheExistingError(int scenario)
        {
            _handler.Body = scenario < 2 ? "{" : "{\"results\":[{\"member_id\":\"invalid\"}]}";
            var response = await Read(scenario % 2 != 0, null);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            Assert.That(response.Item2.Messages.ContainsKey("Error"), Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task HttpFailuresCannotBecomeTerritoryResults(int scenario)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotAcceptable;
            var response = await Read(scenario % 2 != 0, null);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task ExamplePassesAllFiltersAndPrintsTypedResults(int scenario)
        {
            var arguments = new[]
            {
                "territories-v5", "--lat", "0", "--lng", "-2.5", "--date", "2026-01-01",
                "--addresses", "true", "--orders", "false", "--scheduled-start", "2026-01-02",
                "--scheduled-end", "2026-01-03", "--addresses-count", "true", "--orders-count", "false"
            };
            if (scenario != 0) arguments = AppendAsync(arguments);
            Assert.That(await TerritoriesExample.RunAsync(arguments), Is.Zero);
            var query = ReadNamedQuery();
            Assert.That(query.Count, Is.EqualTo(9));
            Assert.That(query["lat"], Is.EqualTo("0"));
            Assert.That(query["lng"], Is.EqualTo("-2.5"));
            Assert.That(query["date"], Is.EqualTo("2026-01-01"));
            Assert.That(query["addresses"], Is.EqualTo("true"));
            Assert.That(query["orders"], Is.EqualTo("false"));
            Assert.That(query["scheduled_start"], Is.EqualTo("2026-01-02"));
            Assert.That(query["scheduled_end"], Is.EqualTo("2026-01-03"));
            Assert.That(query["addresses_count"], Is.EqualTo("true"));
            Assert.That(query["orders_count"], Is.EqualTo("false"));
            var output = _output.ToString();
            Assert.That(output, Does.Contain("Received 3 territories."));
            Assert.That(output, Does.Contain("fixture-id"));
            Assert.That(output, Does.Contain("9007199254740993"));
            Assert.That(output, Does.Contain("9223372036854775807"));
            Assert.That(output, Does.Contain("\"orders_count\": 0"));
            Assert.That(output, Does.Contain("circle"));
            Assert.That(output, Does.Not.Contain("unused"));
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task ExampleAcceptsAnEmptyCollection(int scenario)
        {
            _handler.Body = "{\"results\":[]}";
            var args = scenario == 0 ? new[] { "territories-v5" } : new[] { "territories-v5", "--async" };
            Assert.That(await TerritoriesExample.RunAsync(args), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Received 0 territories."));
            AssertRequest();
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
        public async Task InvalidExampleArgumentsSendNoRequest(int scenario)
        {
            var variants = new[]
            {
                Array.Empty<string>(),
                new[] { "unrelated" },
                new[] { "territories-v5", "--lat" },
                new[] { "territories-v5", "--lat", "NaN" },
                new[] { "territories-v5", "--lng", "Infinity" },
                new[] { "territories-v5", "--lat", "90.1" },
                new[] { "territories-v5", "--lng", "-180.1" },
                new[] { "territories-v5", "--lat", "1,25" },
                new[] { "territories-v5", "--orders", "1" },
                new[] { "territories-v5", "--unknown", "value" },
                new[] { "territories-v5", "--async", "--async" },
                new[] { "territories-v5", "--date", "2026-01-01", "--date", "2026-01-02" }
            };
            Assert.That(await TerritoriesExample.RunAsync(variants[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public async Task HelpSendsNoRequest()
        {
            Assert.That(await TerritoriesExample.RunAsync(new[] { "territories-v5", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("--addresses-count"));
            Assert.That(_output.ToString(), Does.Contain("--scheduled-end"));
        }

        [Test]
        public async Task MissingKeySendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await TerritoriesExample.RunAsync(new[] { "territories-v5" }), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ExampleFailureIsNonzeroAndDoesNotPrintCredentials(int scenario)
        {
            if (scenario == 0) _handler.Status = HttpStatusCode.BadRequest;
            if (scenario == 1) _handler.Body = "{\"status\":false,\"code\":406,\"messages\":{}}";
            if (scenario == 2) _handler.Body = "{";
            if (scenario == 3) _handler.Body = "{\"results\":null}";
            Assert.That(await TerritoriesExample.RunAsync(new[] { "territories-v5", "--async" }), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("api_key="));
            Assert.That(_output.ToString(), Does.Not.Contain("Received"));
        }

        private static string[] AppendAsync(string[] arguments)
        {
            var result = new string[arguments.Length + 1];
            Array.Copy(arguments, result, arguments.Length);
            result[arguments.Length] = "--async";
            return result;
        }

        private static async Task<Tuple<TerritoriesResponse, ResultResponse>> Read(bool asynchronous, TerritoriesQuery query)
        {
            var manager = new TerritoryManagerV5("unused");
            if (asynchronous) return await manager.GetTerritoriesAsync(query);
            var response = manager.GetTerritories(query, out var error);
            return Tuple.Create(response, error);
        }

        private NameValueCollection ReadNamedQuery()
        {
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            // GenericParameters emits a leading separator before named filters.
            if (query.GetValues(null) != null)
            {
                Assert.That(query.GetValues(null), Is.EqualTo(new[] { string.Empty }));
                query.Remove(null);
            }
            return query;
        }

        private void AssertRequest()
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/territories"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("unused"));
            Assert.That(_handler.HasBody, Is.False);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = Payload;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasBody { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasBody = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Body)))
                });
            }
        }
    }
}