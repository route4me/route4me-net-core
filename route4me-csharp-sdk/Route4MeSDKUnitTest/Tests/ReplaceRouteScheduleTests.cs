using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public partial class ReplaceRouteScheduleTests
    {
        private const string RouteId = "private-route.v1";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.ReplaceRouteSchedules).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ReplacementPreservesNestedText(int kind)
        {
            _handler.Kind = kind;
            var text = " {\"enabled\":true,\"mode\":\"daily\",\"daily\":{\"every\":2}} ";
            _handler.Json = "{\"extra\":true,\"data\":[{\"route_id\":\"returned-route\",\"route_name\":\"private route\",\"schedule_uid\":\"outer-id\",\"member_id\":9007199254740991,\"vehicle_id\":\"private-vehicle\",\"schedule\":{\"schedule_uid\":\"inner-id\",\"name\":\"private schedule\",\"root_member_id\":9007199254740991,\"advance_interval\":0,\"advance_schedule_interval_days\":2,\"schedule_blacklist\":[\"2027-01-01\"],\"timezone\":\"UTC\",\"schedule\":" + JsonConvert.SerializeObject(text) + "}},{\"schedule\":{\"schedule\":\"2026-01-01T00:00:00.000Z\"}},{\"schedule\":{\"schedule\":\"\"}},{\"schedule\":{\"schedule\":[]}},{\"schedule\":{\"schedule\":null}},{\"schedule\":{}}]}";
            var result = Replace();
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Data, Has.Length.EqualTo(6));
            var first = result.Item1.Data[0];
            Assert.That(first.RouteId, Is.EqualTo("returned-route"));
            Assert.That(first.RouteName, Is.EqualTo("private route"));
            Assert.That(first.ScheduleUid, Is.EqualTo("outer-id"));
            Assert.That(first.MemberId, Is.EqualTo(9007199254740991));
            Assert.That(first.VehicleId, Is.EqualTo("private-vehicle"));
            Assert.That(first.Schedule.ScheduleUid, Is.EqualTo("inner-id"));
            Assert.That(first.Schedule.Name, Is.EqualTo("private schedule"));
            Assert.That(first.Schedule.RootMemberId, Is.EqualTo(9007199254740991));
            Assert.That(first.Schedule.AdvancedInterval, Is.Zero);
            Assert.That(first.Schedule.AdvancedScheduleIntervalDays, Is.EqualTo(2));
            Assert.That(first.Schedule.ScheduleBlacklist, Is.EqualTo(new[] { "2027-01-01" }));
            Assert.That(first.Schedule.Timezone, Is.EqualTo("UTC"));
            Assert.That(first.Schedule.ScheduleJson, Is.EqualTo(text));
            Assert.That(first.Schedule.ScheduleData, Is.Null);
            Assert.That(first.Schedule.ParametersCollection, Is.Not.Null);
            Assert.That(first.Schedule.ConvertBooleansToInteger, Is.True);
            Assert.That(result.Item1.Data[1].Schedule.ScheduleJson, Is.EqualTo("2026-01-01T00:00:00.000Z"));
            Assert.That(result.Item1.Data[2].Schedule.ScheduleJson, Is.Empty);
            Assert.That(result.Item1.Data[3].Schedule.ScheduleData, Is.Empty);
            Assert.That(result.Item1.Data[3].Schedule.ScheduleJson, Is.Null);
            Assert.That(result.Item1.Data[4].Schedule.ScheduleData, Is.Null);
            Assert.That(result.Item1.Data[4].Schedule.ScheduleJson, Is.Null);
            Assert.That(result.Item1.Data[5].Schedule.ScheduleData, Is.Null);
            Assert.That(result.Item1.Data[5].Schedule.ScheduleJson, Is.Null);
            var outbound = JObject.Parse(R4MeUtils.SerializeObjectToJson(first.Schedule, true));
            Assert.That(outbound.Property("schedule"), Is.Null);
            Assert.That(outbound.Property("ScheduleJson"), Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ReplacementPreservesArraysAndRequest(int kind)
        {
            _handler.Kind = kind;
            _handler.Json = "{\"data\":[{\"schedule\":{\"name\":\"2026-01-01T00:00:00Z\",\"schedule\":[{\"date\":\"2026-01-01T00:00:00Z\",\"enabled\":false,\"every\":0},null,[]]}}]}";
            var request = Request();
            request.MemberId = 0;
            request.AdvancedInterval = 0;
            request.ScheduleBlacklist = Array.Empty<string>();
            request.ScheduleData = JArray.Parse("[{\"enabled\":false,\"every\":0}]");
            var before = R4MeUtils.SerializeObjectToJson(request, new string[0]);
            var original = Replace(original: true, request: request);
            var actual = Replace(request: request);
            AssertEquivalent(original, actual);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data[0].Schedule.ScheduleData[0]["date"].Type,
                Is.EqualTo(original.Item1.Data[0].Schedule.ScheduleData[0]["date"].Type));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Put));
            Assert.That(_handler.Uri.AbsoluteUri, Is.EqualTo(new Uri(R4MEInfrastructureSettingsV5.ReplaceRouteSchedules + "/" + RouteId + request.Serialize()).AbsoluteUri));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Body, Is.EqualTo(before));
            Assert.That(R4MeUtils.SerializeObjectToJson(request, new string[0]), Is.EqualTo(before));
            Assert.That(request.ScheduleUid, Is.EqualTo("private-schedule.v1"));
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
        public void ReplacementAbsentDataMatchesOriginal(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "{}", "null", "{\"data\":null}", "{\"data\":[]}", "{\"data\":[null]}", "{\"data\":[{}]}", "{\"data\":[{\"schedule\":null}]}", "{\"data\":[{\"schedule\":{}}]}", "", "true", "false", "{\"route_id\":\"private-route\",\"schedule\":{\"schedule\":\"{}\"}}" }[scenario];
            AssertEquivalent(Replace(original: true), Replace());
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void ReplacementInvalidBodyKeepsErrors(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "{\"data\":[{\"schedule\":{\"schedule\":{}}}]}", "{\"data\":[{\"schedule\":{\"schedule\":1}}]}", "{\"data\":[{\"schedule\":{\"schedule\":true}}]}", "{\"data\":[", "{} {}", "{\"data\":1}", "[]", "{\"data\":[{\"member_id\":\"invalid\"}]}" }[scenario];
            var original = Replace(original: true);
            var actual = Replace();
            Assert.That(original.Item1, Is.Null);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(actual.Item2.Status, Is.False);
            Assert.That(actual.Item2.Messages.Keys, Is.EquivalentTo(original.Item2.Messages.Keys));
            Assert.That(actual.Item2.Messages["Error"], Is.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ReplacementHttpErrorsMatchOriginal(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.Json = "{\"data\":[{\"schedule\":{\"schedule\":\"private response\"}}]}";
            var original = Replace(original: true);
            var actual = Replace();
            AssertEquivalent(original, actual);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(actual.Item2.Status, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ReplacementOtherContentMatchesOriginal(int scenario)
        {
            _handler.Kind = 2 + scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.OK : HttpStatusCode.BadRequest;
            AssertEquivalent(Replace(original: true), Replace());
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AsyncReplacementRemainsUnchanged(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.OK : HttpStatusCode.BadRequest;
            _handler.Json = scenario % 2 == 0
                ? "{\"data\":[{\"schedule\":{\"schedule\":[]}}]}"
                : "{\"data\":[{\"schedule\":{\"schedule\":\"{}\"}}]}";
            AssertEquivalent(Replace(true, true), Replace(true));
        }

        private static ReplaceRouteScheduleBodyRequest Request()
        {
            return new ReplaceRouteScheduleBodyRequest { ScheduleUid = "private-schedule.v1" };
        }

        private static Tuple<RouteScheduleResponse, ResultResponse> Replace(bool asyncMode = false, bool original = false, ReplaceRouteScheduleBodyRequest request = null)
        {
            var manager = new OriginalReader();
            request = request ?? Request();
            if (original) return manager.ReplaceOriginal(request, asyncMode);
            if (asyncMode) return manager.ReplaceRouteScheduleAsync(RouteId, request).GetAwaiter().GetResult();
            var response = manager.ReplaceRouteSchedule(RouteId, request, out var error);
            return Tuple.Create(response, error);
        }

        private static void AssertEquivalent(Tuple<RouteScheduleResponse, ResultResponse> expected, Tuple<RouteScheduleResponse, ResultResponse> actual)
        {
            Assert.That(R4MeUtils.SerializeObjectToJson(actual.Item1, true), Is.EqualTo(R4MeUtils.SerializeObjectToJson(expected.Item1, true)));
            Assert.That(R4MeUtils.SerializeObjectToJson(actual.Item2, true), Is.EqualTo(R4MeUtils.SerializeObjectToJson(expected.Item2, true)));
        }

        private sealed class OriginalReader : SchedulesManagerV5
        {
            public OriginalReader() : base("unused")
            {
            }

            public Tuple<RouteScheduleResponse, ResultResponse> ReplaceOriginal(ReplaceRouteScheduleBodyRequest request, bool asyncMode)
            {
                var url = R4MEInfrastructureSettingsV5.ReplaceRouteSchedules + "/" + RouteId;
                if (asyncMode)
                {
                    var result = GetJsonObjectFromAPIAsync<RouteScheduleResponse>(request, url, HttpMethodType.Put, null, true, false, serializeBodyWithNewtonJson: true).GetAwaiter().GetResult();
                    return Tuple.Create(result.Item1, result.Item2);
                }
                var response = GetJsonObjectFromAPI<RouteScheduleResponse>(request, url, HttpMethodType.Put, null, false, true, out var error, serializeBodyWithNewtonJson: true);
                return Tuple.Create(response, error);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = "{\"data\":[]}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public string Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(Json);
                HttpContent content = Kind == 0 ? new StreamContent(new MemoryStream(bytes))
                    : Kind == 1 ? new HttpConnectionResponseContent(bytes)
                    : Kind == 2 ? new StringContent(Json) : new ByteArrayContent(bytes);
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Test-only content that reaches the existing connection-content compatibility branch.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}