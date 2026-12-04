using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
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
using Route4MeSDK.DataTypes;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.AvoidanceZones;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.AvoidanceZones;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AvoidanceZonesV5Tests
    {
        private const string Payload = "{\"results\":[{\"territory_id\":\"private-zone\",\"territory_name\":\"Record Montréal 東京\",\"territory_color\":\"00aaff\",\"member_id\":9007199254740993,\"territory\":{\"type\":\"circle\",\"data\":[\"0.000000000000001,0\",\"1000\"]}},{\"territory_id\":\"zero-zone\",\"member_id\":0,\"territory\":{\"type\":\"rect\",\"data\":[\"0,0\",\"1,1\"]}},{\"territory_id\":\"omitted-zone\",\"territory\":{\"type\":\"poly\",\"data\":[\"0,0\",\"1,0\",\"0,1\"]}},{\"member_id\":9223372036854775807},{\"member_id\":null,\"territory\":null}]}";
        private static readonly string[] Envelopes = { "{}", "{\"results\":null}", "null", "{\"results\":[]}", "{\"results\":[null]}", "{\"results\":[{}]}", "{\"results\":[{\"member_id\":null,\"territory\":null}]}", "{\"results\":[{\"territory\":{\"type\":\"circle\",\"data\":null}}]}" };
        private static readonly string[] InvalidBodies = { "{", "{\"results\":1}", "{\"results\":[{\"member_id\":\"invalid\"}]}", "{\"results\":[{\"member_id\":9223372036854775808}]}", "{\"results\":[", "" };
        private static readonly string[] UnavailableBodies = { "{}", "null", "{\"results\":null}", "{\"results\":[null]}", "{" };
        private static readonly string[][] InvalidArguments =
        {
            Array.Empty<string>(), new[] { "different-command" }, new[] { "avoidance-zones-v5", "--unknown", "1" },
            new[] { "avoidance-zones-v5", "--position-lat" }, new[] { "avoidance-zones-v5", "--position-lat", "NaN" },
            new[] { "avoidance-zones-v5", "--position-lng", "Infinity" }, new[] { "avoidance-zones-v5", "--distance", "1,5" },
            new[] { "avoidance-zones-v5", "--distance", "1", "--distance", "2" }, new[] { "avoidance-zones-v5", "--async", "--async" },
            new[] { "avoidance-zones-v5", "--help", "--async" }, new[] { "avoidance-zones-v5", "--distance", "1e999" },
            new[] { "avoidance-zones-v5", "--position-lat", "--async" }
        };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.AvoidanceZones).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> EmptyQueries() => Cases("EmptyQuery", 2);
        public static IEnumerable<TestCaseData> Cultures() => Cases("Culture", 3);
        public static IEnumerable<TestCaseData> ZeroFilters() => Cases("Zero", 3);
        public static IEnumerable<TestCaseData> NonfiniteFilters() => Cases("Nonfinite", 9);
        public static IEnumerable<TestCaseData> FiniteBoundaryFilters() => Cases("FiniteBoundary", 9);
        public static IEnumerable<TestCaseData> ContentShapes() => Cases("Content", 3);
        public static IEnumerable<TestCaseData> EnvelopeCases() => Cases("Envelope", 8);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 6);
        public static IEnumerable<TestCaseData> ErrorCases() => Cases("HttpError", 3);
        public static IEnumerable<TestCaseData> ExampleQueries() => Cases("Example", 3);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 5);
        public static IEnumerable<TestCaseData> InvalidArgumentCases()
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

        [TestCaseSource(nameof(EmptyQueries))]
        public async Task OmittedFiltersStayOmitted(int scenario, bool asynchronous)
        {
            var result = await Read(asynchronous, scenario == 0 ? null : new AvoidanceZonesQuery());
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Results.Length, Is.EqualTo(5));
            Assert.That(NamedQuery().Count, Is.Zero);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(Cultures))]
        public async Task AllFiltersUseInvariantFormattingWithoutChangingInput(int scenario, bool asynchronous)
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(new[] { "en-US", "fr-FR", "de-DE" }[scenario]);
                var query = new AvoidanceZonesQuery { PositionLatitude = 1.25, PositionLongitude = -2.5, Distance = 3.75 };
                var result = await Read(asynchronous, query);
                Assert.That(result.Item2, Is.Null);
                var actual = NamedQuery();
                Assert.That(actual.Count, Is.EqualTo(3));
                Assert.That(actual["position_lat"], Is.EqualTo("1.25"));
                Assert.That(actual["position_lng"], Is.EqualTo("-2.5"));
                Assert.That(actual["distance"], Is.EqualTo("3.75"));
                Assert.That(query.PositionLatitude, Is.EqualTo(1.25));
                Assert.That(query.PositionLongitude, Is.EqualTo(-2.5));
                Assert.That(query.Distance, Is.EqualTo(3.75));
                AssertRequestAndDisposal();
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }

        [TestCaseSource(nameof(ZeroFilters))]
        public async Task EachOptionalFilterRetainsExplicitZero(int scenario, bool asynchronous)
        {
            var query = new AvoidanceZonesQuery();
            if (scenario == 0) query.PositionLatitude = 0;
            else if (scenario == 1) query.PositionLongitude = 0;
            else query.Distance = 0;
            var result = await Read(asynchronous, query);
            Assert.That(result.Item2, Is.Null);
            var actual = NamedQuery();
            Assert.That(actual.Count, Is.EqualTo(1));
            Assert.That(actual[new[] { "position_lat", "position_lng", "distance" }[scenario]], Is.EqualTo("0"));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(NonfiniteFilters))]
        public void NonfiniteFiltersFailBeforeTransport(int scenario, bool asynchronous)
        {
            var field = scenario / 3;
            var value = new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity }[scenario % 3];
            var query = SingleFilter(field, value);
            var error = Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await Read(asynchronous, query));
            Assert.That(error.ParamName, Is.EqualTo(new[] { "PositionLatitude", "PositionLongitude", "Distance" }[field]));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(FiniteBoundaryFilters))]
        public async Task FiniteValuesAreSentWithoutInventedBounds(int scenario, bool asynchronous)
        {
            var field = scenario / 3;
            var value = new[] { double.MinValue, double.MaxValue, double.Epsilon }[scenario % 3];
            var result = await Read(asynchronous, SingleFilter(field, value));
            Assert.That(result.Item2, Is.Null);
            var actual = NamedQuery();
            Assert.That(actual.Count, Is.EqualTo(1));
            Assert.That(actual[new[] { "position_lat", "position_lng", "distance" }[field]], Is.EqualTo(value.ToString("R", CultureInfo.InvariantCulture)));
            AssertRequestAndDisposal();
        }

        private static AvoidanceZonesQuery SingleFilter(int field, double value)
        {
            var query = new AvoidanceZonesQuery();
            if (field == 0) query.PositionLatitude = value;
            else if (field == 1) query.PositionLongitude = value;
            else query.Distance = value;
            return query;
        }

        [TestCaseSource(nameof(ContentShapes))]
        public async Task ReadsTypedEnvelopeAndReleasesResponseOwner(int scenario, bool asynchronous)
        {
            _handler.ContentShape = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            var rows = result.Item1.Results;
            Assert.That(rows.Length, Is.EqualTo(5));
            Assert.That(rows[0].TerritoryId, Is.EqualTo("private-zone"));
            Assert.That(rows[0].TerritoryName, Is.EqualTo("Record Montréal 東京"));
            Assert.That(rows[0].TerritoryColor, Is.EqualTo("00aaff"));
            Assert.That(rows[0].MemberId, Is.EqualTo(9007199254740993L));
            Assert.That(rows[0].Territory.Type, Is.EqualTo("circle"));
            Assert.That(rows[0].Territory.Data, Is.EqualTo(new[] { "0.000000000000001,0", "1000" }));
            Assert.That(rows[1].MemberId, Is.Zero);
            Assert.That(rows[1].Territory.Type, Is.EqualTo("rect"));
            Assert.That(rows[1].Territory.Data, Is.EqualTo(new[] { "0,0", "1,1" }));
            Assert.That(rows[2].MemberId, Is.Null);
            Assert.That(rows[2].Territory.Type, Is.EqualTo("poly"));
            Assert.That(rows[2].Territory.Data, Is.EqualTo(new[] { "0,0", "1,0", "0,1" }));
            Assert.That(rows[3].MemberId, Is.EqualTo(long.MaxValue));
            Assert.That(rows[4].MemberId, Is.Null);
            Assert.That(rows[4].Territory, Is.Null);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(EnvelopeCases))]
        public async Task PreservesAbsentNullAndEmptyValues(int scenario, bool asynchronous)
        {
            _handler.Body = Envelopes[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item2, Is.Null);
            if (scenario == 2) Assert.That(result.Item1, Is.Null);
            else if (scenario < 2) Assert.That(result.Item1.Results, Is.Null);
            else if (scenario == 3) Assert.That(result.Item1.Results, Is.Empty);
            else if (scenario == 4) Assert.That(result.Item1.Results.Single(), Is.Null);
            else if (scenario == 7)
            {
                Assert.That(result.Item1.Results.Single().Territory.Type, Is.EqualTo("circle"));
                Assert.That(result.Item1.Results.Single().Territory.Data, Is.Null);
            }
            else
            {
                Assert.That(result.Item1.Results.Single().MemberId, Is.Null);
                Assert.That(result.Item1.Results.Single().Territory, Is.Null);
            }
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task ParseFailuresKeepTheExistingErrorAndDisposeOwners(int scenario, bool asynchronous)
        {
            _handler.Body = InvalidBodies[scenario];
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(ErrorCases))]
        public async Task HttpFailuresCannotReturnZoneRecords(int scenario, bool asynchronous)
        {
            _handler.Status = new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotAcceptable }[scenario];
            _handler.ContentShape = scenario;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            AssertRequestAndDisposal();
        }

        [Test]
        public void LegacyModelKeepsItsStringMemberId()
        {
            Assert.That(typeof(AvoidanceZone).GetProperty("MemberId").PropertyType, Is.EqualTo(typeof(string)));
            var json = JObject.Parse(R4MeUtils.SerializeObjectToJson(new AvoidanceZone { MemberId = "opaque-member" }));
            Assert.That(json["member_id"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)json["member_id"], Is.EqualTo("opaque-member"));
        }

        [TestCaseSource(nameof(ExampleQueries))]
        public async Task ExplicitExamplePrintsOnlyCount(int scenario, bool asynchronous)
        {
            var arguments = new List<string> { "avoidance-zones-v5" };
            if (scenario > 0) arguments.AddRange(new[] { "--position-lat", scenario == 1 ? "0" : "1.25", "--position-lng", scenario == 1 ? "0" : "-2.5", "--distance", scenario == 1 ? "0" : "3.75" });
            if (asynchronous) arguments.Add("--async");
            Assert.That(await AvoidanceZonesExample.RunAsync(arguments.ToArray()), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Received 5 avoidance zones."));
            Assert.That(NamedQuery().Count, Is.EqualTo(scenario == 0 ? 0 : 3));
            if (scenario > 0)
            {
                Assert.That(NamedQuery()["position_lat"], Is.EqualTo(scenario == 1 ? "0" : "1.25"));
                Assert.That(NamedQuery()["position_lng"], Is.EqualTo(scenario == 1 ? "0" : "-2.5"));
                Assert.That(NamedQuery()["distance"], Is.EqualTo(scenario == 1 ? "0" : "3.75"));
            }
            AssertRequestAndDisposal();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptyCollectionPrintsZero(bool asynchronous)
        {
            _handler.Body = "{\"results\":[]}";
            Assert.That(await AvoidanceZonesExample.RunAsync(ExampleArgs(asynchronous)), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Received 0 avoidance zones."));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task ExampleDoesNotTurnMissingRecordsIntoZero(int scenario, bool asynchronous)
        {
            _handler.Body = UnavailableBodies[scenario];
            Assert.That(await AvoidanceZonesExample.RunAsync(ExampleArgs(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The request did not return an available avoidance-zone collection."));
            AssertRequestAndDisposal();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExampleDoesNotPrintFailedResponseRecords(bool asynchronous)
        {
            _handler.Status = HttpStatusCode.NotAcceptable;
            Assert.That(await AvoidanceZonesExample.RunAsync(ExampleArgs(asynchronous)), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("The request did not return an available avoidance-zone collection."));
            AssertRequestAndDisposal();
        }

        [TestCaseSource(nameof(InvalidArgumentCases))]
        public async Task InvalidArgumentsMakeNoRequest(int scenario)
        {
            Assert.That(await AvoidanceZonesExample.RunAsync(InvalidArguments[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task MissingKeyMakesNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AvoidanceZonesExample.RunAsync(ExampleArgs(false)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpMakesNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AvoidanceZonesExample.RunAsync(new[] { "avoidance-zones-v5", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("--position-lat").And.Contain("--position-lng").And.Contain("--distance"));
        }

        private static string[] ExampleArgs(bool asynchronous) => asynchronous ? new[] { "avoidance-zones-v5", "--async" } : new[] { "avoidance-zones-v5" };

        private static async Task<Tuple<AvoidanceZonesResponse, ResultResponse>> Read(bool asynchronous, AvoidanceZonesQuery query = null)
        {
            var manager = new AvoidanceZoneManagerV5("fixture-bearer");
            if (asynchronous) return await manager.GetAvoidanceZonesAsync(query);
            var result = manager.GetAvoidanceZones(query, out var error);
            return Tuple.Create(result, error);
        }

        private NameValueCollection NamedQuery()
        {
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            if (query.AllKeys.Contains(null))
            {
                Assert.That(query[null], Is.Empty);
                query.Remove(null);
            }
            return query;
        }

        private void AssertRequestAndDisposal()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/avoidance"));
            Assert.That(NamedQuery()["api_key"], Is.Null);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            Assert.That(_handler.RequestHasContent, Is.False);
            Assert.That(_handler.Response.DisposeCalls, Is.EqualTo(1));
            Assert.That(_handler.ContentProbe.DisposeCalls, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("private-zone").And.Not.Contain("Record Montréal").And.Not.Contain("fixture-bearer"));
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