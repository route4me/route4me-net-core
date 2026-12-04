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
    public partial class DeleteScheduleTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.Schedules).GetLeftPart(UriPartial.Authority);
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
        [TestCase(2)]
        [TestCase(3)]
        public void CanonicalDeleteStringPreserved(int scenario)
        {
            _handler.Kind = scenario / 2;
            var text = "{\"enabled\":true,\"mode\":\"daily\",\"from\":\"2019-06-05\"}";
            _handler.Json = "{\"data\":[{\"name\":\"private schedule\",\"schedule_uid\":\"returned-id\",\"root_member_id\":9007199254740991,\"advance_interval\":0,\"advance_schedule_interval_days\":2,\"schedule_blacklist\":[\"2027-01-01\"],\"timezone\":\"UTC\",\"schedule\":" + JsonConvert.SerializeObject(text) + "},{\"schedule\":\"2026-01-01T00:00:00.000Z\"},{\"schedule\":\"\"},{\"schedule\":[]},{\"schedule\":null},{}]}";
            var parameters = Parameters(scenario % 2 != 0);
            var before = R4MeUtils.SerializeObjectToJson(parameters);
            var result = new SchedulesManagerV5("unused").DeleteSchedule(parameters, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result.Data, Has.Length.EqualTo(6));
            var first = result.Data[0];
            Assert.That(first.ScheduleJson, Is.EqualTo(text));
            Assert.That(first.ScheduleData, Is.Null);
            Assert.That(first.ScheduleUid, Is.EqualTo("returned-id"));
            Assert.That(first.Name, Is.EqualTo("private schedule"));
            Assert.That(first.RootMemberId, Is.EqualTo(9007199254740991));
            Assert.That(first.AdvancedInterval, Is.Zero);
            Assert.That(first.AdvancedScheduleIntervalDays, Is.EqualTo(2));
            Assert.That(first.ScheduleBlacklist, Is.EqualTo(new[] { "2027-01-01" }));
            Assert.That(first.Timezone, Is.EqualTo("UTC"));
            Assert.That(first.ParametersCollection, Is.Not.Null);
            Assert.That(first.ConvertBooleansToInteger, Is.True);
            Assert.That(result.Data[1].ScheduleJson, Is.EqualTo("2026-01-01T00:00:00.000Z"));
            Assert.That(result.Data[2].ScheduleJson, Is.Empty);
            Assert.That(result.Data[3].ScheduleData, Is.Empty);
            Assert.That(result.Data[3].ScheduleJson, Is.Null);
            Assert.That(result.Data[4].ScheduleJson, Is.Null);
            Assert.That(result.Data[4].ScheduleData, Is.Null);
            Assert.That(result.Data[5].ScheduleJson, Is.Null);
            Assert.That(result.Data[5].ScheduleData, Is.Null);
            var outbound = JObject.Parse(R4MeUtils.SerializeObjectToJson(first, true));
            Assert.That(outbound.Property("ScheduleJson"), Is.Null);
            Assert.That(outbound.Property("schedule"), Is.Null);
            Assert.That(outbound["schedule_uid"].Value<string>(), Is.EqualTo("returned-id"));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(_handler.Uri.AbsoluteUri, Is.EqualTo(new Uri(R4MEInfrastructureSettingsV5.Schedules + "/" + parameters.ScheduleUid + parameters.Serialize()).AbsoluteUri));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Body, Is.EqualTo(before));
            Assert.That(R4MeUtils.SerializeObjectToJson(parameters), Is.EqualTo(before));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void DeleteLegacyArrayMatchesOriginal(int kind)
        {
            _handler.Kind = kind;
            _handler.Json = "{\"data\":[{\"name\":\"2026-01-01T00:00:00Z\",\"schedule\":[{\"date\":\"2026-01-01T00:00:00Z\",\"enabled\":false},null,[]]},{\"schedule\":[]}]}";
            var baseline = Delete(false, true);
            var actual = Delete(false);
            AssertEquivalent(baseline, actual);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data[0].ScheduleData[0]["date"].Type, Is.EqualTo(baseline.Item1.Data[0].ScheduleData[0]["date"].Type));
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
        public void DeleteAbsentBodyMatchesOriginal(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "{}", "null", "{\"data\":null}", "{\"data\":[]}", "{\"data\":[null]}", "{\"data\":[{}]}", "{\"data\":[{\"schedule\":null}]}" }[scenario / 2];
            AssertEquivalent(Delete(false, true), Delete(false));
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
        public void DeleteInvalidBodyMatchesOriginal(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Json = new[] { "{\"data\":[{\"schedule\":{}}]}", "{\"data\":[{\"schedule\":1}]}", "{\"data\":[{\"schedule\":true}]}", "{\"data\":[", "{} {}", "{\"data\":1}", "[]", "{\"data\":[{\"advance_interval\":\"invalid\"}]}" }[scenario / 2];
            var baseline = Delete(false, true);
            var actual = Delete(false);
            Assert.That(baseline.Item1, Is.Null);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(actual.Item2.Status, Is.False);
            Assert.That(actual.Item2.Messages.Keys, Is.EquivalentTo(baseline.Item2.Messages.Keys));
            Assert.That(actual.Item2.Messages["Error"], Is.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DeleteHttpFailureMatchesOriginal(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.Json = "{\"data\":[{\"schedule\":\"private response\"}]}";
            var baseline = Delete(false, true);
            var actual = Delete(false);
            AssertEquivalent(baseline, actual);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(actual.Item2.Status, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DeleteOtherContentMatchesOriginal(int scenario)
        {
            _handler.Kind = 2 + scenario % 2;
            _handler.Status = scenario < 2 ? HttpStatusCode.OK : HttpStatusCode.BadRequest;
            _handler.Json = "{\"data\":[{\"schedule\":[]}]}";
            AssertEquivalent(Delete(false, true), Delete(false));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void AsyncDeleteStaysUnchanged(int scenario)
        {
            _handler.Kind = scenario % 2;
            _handler.Status = scenario < 4 ? HttpStatusCode.OK : HttpStatusCode.BadRequest;
            _handler.Json = scenario / 2 % 2 == 0
                ? "{\"data\":[{\"schedule\":[]}]}"
                : "{\"data\":[{\"schedule\":\"{\\\"enabled\\\":true}\"}]}";
            AssertEquivalent(Delete(true, true), Delete(true));
        }

        private Tuple<ScheduleList, ResultResponse> Delete(bool asyncMode, bool original = false)
        {
            var manager = new OriginalReader();
            var parameters = Parameters(false);
            if (original) return manager.DeleteOriginal(parameters, asyncMode);
            if (asyncMode) return manager.DeleteScheduleAsync(parameters).GetAwaiter().GetResult();
            var response = manager.DeleteSchedule(parameters, out var error);
            return Tuple.Create(response, error);
        }

        private static DeleteScheduleParameters Parameters(bool withRoutes)
        {
            return new DeleteScheduleParameters
            {
                ScheduleUid = Uri.EscapeDataString("schedule.v1 /%?#"),
                WithRoutes = withRoutes
            };
        }

        private static void AssertEquivalent(Tuple<ScheduleList, ResultResponse> expected, Tuple<ScheduleList, ResultResponse> actual)
        {
            Assert.That(R4MeUtils.SerializeObjectToJson(actual.Item1, true), Is.EqualTo(R4MeUtils.SerializeObjectToJson(expected.Item1, true)));
            Assert.That(R4MeUtils.SerializeObjectToJson(actual.Item2, true), Is.EqualTo(R4MeUtils.SerializeObjectToJson(expected.Item2, true)));
        }

        private sealed class OriginalReader : SchedulesManagerV5
        {
            public OriginalReader() : base("unused")
            {
            }

            public Tuple<ScheduleList, ResultResponse> DeleteOriginal(DeleteScheduleParameters parameters, bool asyncMode)
            {
                var url = R4MEInfrastructureSettingsV5.Schedules + "/" + parameters.ScheduleUid;
                if (asyncMode)
                {
                    var result = GetJsonObjectFromAPIAsync<ScheduleList>(parameters, url, HttpMethodType.Delete, null, true, false).GetAwaiter().GetResult();
                    return Tuple.Create(result.Item1, result.Item2);
                }
                var response = GetJsonObjectFromAPI<ScheduleList>(parameters, url, HttpMethodType.Delete, false, true, out var error);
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