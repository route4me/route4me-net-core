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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyVehiclePaginationTests
    {
        private const string Item = "{\"vehicle_id\":\"fixture-vehicle\",\"vehicle_alias\":\"2030-01-02T03:04:05.000Z\",\"member_id\":4102444800,\"vehicle_model_year\":0,\"vehicle_cost_new\":0,\"purchased_new\":false,\"is_deleted\":false,\"facility_ids\":[],\"vehicle_vin\":null}";
        private const string ArrayBody = "[" + Item + "]";
        private const string EnvelopeBody = "{\"current_page\":2,\"data\":" + ArrayBody + ",\"per_page\":7,\"total\":1,\"next_page_url\":null}";
        private static readonly string[] LegacyBodies =
        {
            "null", "[]", "[null]", ArrayBody, "false", "[", "[{\"vehicle_model_year\":\"invalid\"}]"
        };
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.Vehicle_V4).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        public static IEnumerable<TestCaseData> SuccessCases()
        {
            foreach (bool wrapped in new[] { false, true })
                foreach (bool useAsync in new[] { false, true })
                    foreach (bool nonSeekable in new[] { false, true })
                        foreach (bool unicode in new[] { false, true })
                            yield return new TestCaseData(wrapped, useAsync, nonSeekable, unicode)
                                .SetName($"Contract_{wrapped}_{useAsync}_{nonSeekable}_{unicode}");
        }

        public static IEnumerable<TestCaseData> LegacyCases()
        {
            for (int scenario = 0; scenario < LegacyBodies.Length; scenario++)
                foreach (bool useAsync in new[] { false, true })
                    yield return new TestCaseData(scenario, useAsync).SetName($"Legacy_{scenario}_{useAsync}");
        }

        public static IEnumerable<TestCaseData> EnvelopeCases()
        {
            for (int scenario = 0; scenario < 4; scenario++)
                foreach (bool useAsync in new[] { false, true })
                    yield return new TestCaseData(scenario, useAsync).SetName($"Envelope_{scenario}_{useAsync}");
        }

        public static IEnumerable<TestCaseData> InvalidCases()
        {
            for (int scenario = 0; scenario < 5; scenario++)
                foreach (bool useAsync in new[] { false, true })
                    yield return new TestCaseData(scenario, useAsync).SetName($"Invalid_{scenario}_{useAsync}");
        }

        [SetUp]
        public void InstallTransport()
        {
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
            _handler.Dispose();
        }

        [TestCaseSource(nameof(SuccessCases))]
        public async Task ReadsArraysAndPaginatedEnvelopes(bool wrapped, bool useAsync, bool nonSeekable, bool unicode)
        {
            _handler.Json = wrapped ? EnvelopeBody : ArrayBody;
            _handler.NonSeekable = nonSeekable;
            _handler.Unicode = unicode;
            Vehicle[] baseline = null;
            bool originalEncodingRejected = false;
            try
            {
                baseline = ReadBaseline(ArrayBody, unicode);
            }
            catch (Exception error)
            {
                Assert.That(unicode, Is.True, "The original decoder must accept the UTF-8 vehicle array.");
                originalEncodingRejected = true;
                TestContext.WriteLine($"Original decoder rejected UTF-16 with BOM: {error.GetType().Name}.");
            }
            var result = await Invoke(useAsync, wrapped);
            if (originalEncodingRejected)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
                AssertRequest(wrapped);
                return;
            }
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1?.Length, Is.EqualTo(1));
            AssertVehicle(result.Item1[0]);
            Assert.That(result.Item1[0].ParametersCollection == null, Is.EqualTo(baseline[0].ParametersCollection == null));
            Assert.That(result.Item1[0].ConvertBooleansToInteger, Is.EqualTo(baseline[0].ConvertBooleansToInteger));
            AssertRequest(wrapped);
        }

        [Test]
        public void OriginalArrayDecoderCannotRecoverThePaginatedVehicle()
        {
            Vehicle[] baseline = null;
            try
            {
                baseline = ReadBaseline(EnvelopeBody);
                TestContext.WriteLine($"Original decoder array length: {baseline?.Length.ToString() ?? "null"}.");
            }
            catch (Exception error)
            {
                TestContext.WriteLine($"Original decoder exception type: {error.GetType().Name}.");
            }
            Assert.That(baseline?.Length == 1 && baseline[0]?.VehicleId == "fixture-vehicle", Is.False);
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(LegacyCases))]
        public async Task PreservesOriginalArrayDecoderBehavior(int scenario, bool useAsync)
        {
            _handler.Json = LegacyBodies[scenario];
            Vehicle[] baseline = null;
            bool failed = false;
            try
            {
                baseline = ReadBaseline(_handler.Json);
            }
            catch (Exception)
            {
                failed = true;
            }
            var result = await Invoke(useAsync, false);
            Assert.That(!string.IsNullOrEmpty(result.Item2), Is.EqualTo(failed));
            if (failed) Assert.That(result.Item1, Is.Null);
            else
            {
                Assert.That(result.Item1 == null, Is.EqualTo(baseline == null));
                Assert.That(result.Item1?.Length, Is.EqualTo(baseline?.Length));
                if (baseline?.Length > 0)
                {
                    Assert.That(result.Item1[0] == null, Is.EqualTo(baseline[0] == null));
                    if (baseline[0] != null) AssertVehicle(result.Item1[0]);
                }
            }
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(EnvelopeCases))]
        public async Task PreservesEmptyAndNullData(int scenario, bool useAsync)
        {
            var bodies = new[] { "{\"data\":[]}", "{\"data\":null}", "{\"data\":[null]}", "{\"unknown\":{\"data\":[]},\"data\":[" + Item + ",null]}" };
            _handler.Json = bodies[scenario];
            var result = await Invoke(useAsync, true);
            Assert.That(result.Item2, Is.Empty);
            if (scenario == 1) Assert.That(result.Item1, Is.Null);
            else
            {
                Assert.That(result.Item1.Length, Is.EqualTo(scenario == 0 ? 0 : scenario == 2 ? 1 : 2));
                if (scenario == 2) Assert.That(result.Item1[0], Is.Null);
                if (scenario == 3)
                {
                    AssertVehicle(result.Item1[0]);
                    Assert.That(result.Item1[1], Is.Null);
                }
            }
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task RejectsMissingOrInvalidEnvelopeData(int scenario, bool useAsync)
        {
            _handler.Json = new[] { "{}", "{\"status\":false}", "{\"Data\":[]}", "{\"data\":\"invalid\"}", "{\"data\":[" }[scenario];
            var result = await Invoke(useAsync, true);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task HttpFailureDoesNotReturnVehicles(bool wrapped, bool useAsync)
        {
            _handler.Json = wrapped ? EnvelopeBody : ArrayBody;
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Invoke(useAsync, wrapped);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        private static Vehicle[] ReadBaseline(string json, bool unicode = false)
        {
            using (var stream = new MemoryStream(Encode(json, unicode)))
                return stream.ReadObject<Vehicle[]>();
        }

        private static byte[] Encode(string json, bool unicode)
        {
            Encoding encoding = unicode ? Encoding.Unicode : new UTF8Encoding(false);
            return encoding.GetPreamble().Concat(encoding.GetBytes(json)).ToArray();
        }

        private static void AssertVehicle(Vehicle vehicle)
        {
            Assert.That(vehicle.VehicleId, Is.EqualTo("fixture-vehicle"));
            Assert.That(vehicle.VehicleAlias, Is.EqualTo("2030-01-02T03:04:05.000Z"));
            Assert.That(vehicle.MemberId, Is.EqualTo(4102444800L));
            Assert.That(vehicle.VehicleModelYear, Is.Zero);
            Assert.That(vehicle.VehicleCostNew, Is.Zero);
            Assert.That(vehicle.PurchasedNew, Is.False);
            Assert.That(vehicle.IsDeleted, Is.False);
            Assert.That(vehicle.FacilityIds, Is.Empty);
            Assert.That(vehicle.VehicleVin, Is.Null);
        }

        private static async Task<Tuple<Vehicle[], string>> Invoke(bool useAsync, bool pagination)
        {
            // Empty key: the synthetic request contains no credentials in its URI or headers.
            var manager = new Route4MeManager(string.Empty);
            var parameters = new VehicleParameters { WithPagination = pagination, Page = 2, PerPage = 7 };
#pragma warning disable CS0618 // Regression coverage for the preserved obsolete public methods.
            if (useAsync) return await manager.GetVehiclesAsync(parameters);
            var vehicles = manager.GetVehicles(parameters, out var error);
#pragma warning restore CS0618
            Assert.That(parameters.WithPagination, Is.EqualTo(pagination));
            Assert.That(parameters.Page, Is.EqualTo(2));
            Assert.That(parameters.PerPage, Is.EqualTo(7));
            return Tuple.Create(vehicles, error);
        }

        private void AssertRequest(bool pagination)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.Host, Is.EqualTo("wh.route4me.com"));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/vehicles"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            Assert.That(query["with_pagination"], Is.EqualTo(pagination ? "1" : "0"));
            Assert.That(query["page"], Is.EqualTo("2"));
            Assert.That(query["perPage"], Is.EqualTo("7"));
            Assert.That(query.AllKeys.Count(key => !string.IsNullOrEmpty(key)), Is.EqualTo(3));
            Assert.That(_handler.Authorization, Is.Null);
            Assert.That(_handler.Body, Is.Null);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = ArrayBody;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool NonSeekable { get; set; }
            public bool Unicode { get; set; }
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Body { get; private set; }
            public string Authorization { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Method = request.Method;
                Uri = request.RequestUri;
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                Authorization = request.Headers.Authorization?.ToString();
                var bytes = Encode(Json, Unicode);
                HttpContent content = NonSeekable ? new StreamContent(new NonSeekableStream(bytes)) : new ByteArrayContent(bytes);
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        private sealed class NonSeekableStream : MemoryStream
        {
            internal NonSeekableStream(byte[] bytes) : base(bytes)
            {
            }

            public override bool CanSeek => false;
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
        }
    }
}