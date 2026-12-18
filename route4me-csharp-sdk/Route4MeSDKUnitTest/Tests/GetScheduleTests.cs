using System;
using System.Collections;
using System.IO;
using System.Linq;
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
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GetScheduleTests
    {
        private const string ScheduleId = "private-schedule.v1";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.Schedules).GetLeftPart(UriPartial.Authority);
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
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
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DocumentedStringIsPreserved(bool asyncMode)
        {
            AssertString(asyncMode, "{\"enabled\":true,\"mode\":\"daily\",\"daily\":{\"every\":2},\"from\":\"2019-06-05\"}");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyStringIsPreserved(bool asyncMode)
        {
            AssertString(asyncMode, string.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DateLookingStringIsPreserved(bool asyncMode)
        {
            AssertString(asyncMode, "2026-01-01T00:00:00.000Z");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LegacyArrayMatchesOriginalReader(bool asyncMode)
        {
            _handler.Json = "{\"data\":[{\"name\":\"2026-01-01T00:00:00Z\",\"schedule_uid\":\"private-schedule\",\"root_member_id\":9007199254740991,\"advance_interval\":0,\"advance_schedule_interval_days\":2,\"schedule_blacklist\":[\"2026-01-01T00:00:00Z\"],\"timezone\":\"UTC\",\"schedule\":[{\"date\":\"2026-01-01T00:00:00Z\",\"enabled\":false,\"every\":0},null,[]]},{\"schedule\":[]}]}";
            var baseline = Read(asyncMode, true);
            var actual = Read(asyncMode);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(Serialize(actual.Item1), Is.EqualTo(Serialize(baseline.Item1)));
            Assert.That(actual.Item1.Data[0].ScheduleData[0]["date"].Type, Is.EqualTo(baseline.Item1.Data[0].ScheduleData[0]["date"].Type));
            Assert.That(actual.Item1.Data[0].GetType(), Is.EqualTo(typeof(Schedule)));
            Assert.That(actual.Item1.Data[0].ParametersCollection, Is.Not.Null);
            Assert.That(actual.Item1.Data[0].ConvertBooleansToInteger, Is.True);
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
        public void AbsentDataMatchesOriginalReader(int scenario)
        {
            _handler.Json = new[] { "{}", "null", "{\"data\":null}", "{\"data\":[]}", "{\"data\":[null]}", "{\"data\":[{}]}", "{\"data\":[{\"schedule\":null}]}", "{\"Data\":[{\"SCHEDULE\":[]}]}" }[scenario / 2];
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(Serialize(actual.Item1), Is.EqualTo(Serialize(baseline.Item1)));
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
        public void RejectedBodyPreservesError(int scenario)
        {
            _handler.Json = new[] { "{\"data\":[{\"schedule\":{}}]}", "{\"data\":[{\"schedule\":1}]}", "{\"data\":[{\"schedule\":true}]}", "{\"data\":[", "{} {}", "{\"data\":1}", "[]", "{\"data\":[{\"advance_interval\":\"invalid\"}]}" }[scenario / 2];
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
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
        public void HttpFailuresRetainErrors(int scenario)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.Json = "{\"data\":[{\"schedule\":[] }]}";
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(Serialize(actual.Item2), Is.EqualTo(Serialize(baseline.Item2)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PaginatedEndpointKeepsOriginalReader(bool asyncMode)
        {
            _handler.Json = "{\"data\":[{\"schedule\":\"{}\"}]}";
            var manager = new SchedulesManagerV5("unused");
            ResultResponse error;
            ScheduleList response;
            if (asyncMode)
            {
                var result = manager.GetScheduleListWithPaginationAsync(new SchedulesParametersPaginated()).GetAwaiter().GetResult();
                response = result.Item1;
                error = result.Item2;
            }
            else response = manager.GetScheduleListWithPagination(new SchedulesParametersPaginated(), out error);
            Assert.That(response, Is.Null);
            Assert.That(error.Status, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InnerTextIsNotReinterpreted(bool asyncMode)
        {
            AssertString(asyncMode, "not an inner JSON document");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void RepeatedScheduleFieldsKeepLastValue(int scenario)
        {
            var fields = new[] { "\"schedule\":\"{}\",\"schedule\":[]", "\"schedule\":[],\"SCHEDULE\":\"{}\"", "\"schedule\":[],\"schedule\":null", "\"schedule\":\"{}\",\"schedule\":null" }[scenario / 2];
            _handler.Json = "{\"data\":[{" + fields + "}]}";
            var actual = Read(scenario % 2 != 0);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data[0].ScheduleData != null, Is.EqualTo(scenario / 2 == 0));
            Assert.That(actual.Item1.Data[0].ScheduleJson, Is.EqualTo(scenario / 2 == 1 ? "{}" : null));
        }

        [Test]
        public void ReadOnlyTextDoesNotChangeOutboundMetadata()
        {
            _handler.Json = "{\"data\":[{\"name\":\"private-name\",\"schedule\":\"{}\"}]}";
            var model = Read(false).Item1.Data[0];
            Assert.That(typeof(Schedule).GetProperty(nameof(Schedule.ScheduleData)).PropertyType, Is.EqualTo(typeof(JArray)));
            Assert.That(typeof(Schedule).GetProperty(nameof(Schedule.ScheduleJson)).GetSetMethod(), Is.Null);
            var ordinary = new Schedule { Name = model.Name };
            Assert.That(Serialize(model), Is.EqualTo(Serialize(ordinary)));
            using (var actual = new MemoryStream())
            using (var expected = new MemoryStream())
            {
                var expectedError = Assert.Throws<System.Runtime.Serialization.InvalidDataContractException>(() =>
                    new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Schedule)).WriteObject(expected, ordinary));
                var actualError = Assert.Throws<System.Runtime.Serialization.InvalidDataContractException>(() =>
                    new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Schedule)).WriteObject(actual, model));
                Assert.That(actualError.Message, Is.EqualTo(expectedError.Message));
                Assert.That(actualError.Message, Does.Contain("JToken"));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ExampleReportsOnlyCounts(int scenario)
        {
            _handler.Json = scenario < 2 ? "{\"data\":[{\"name\":\"private-name\",\"schedule\":\"private-text\"}]}" : "{\"data\":[{\"schedule\":[]}]}";
            const string rawUid = "private.v1 /?#+%東京";
            var args = scenario % 2 == 0 ? new[] { "get-schedule", rawUid } : new[] { "get-schedule", rawUid, "--async" };
            Assert.That(GetScheduleExample.Run(args), Is.Zero);
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/schedules/" + Uri.EscapeDataString(rawUid)));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Uri.Query.Trim('?', '&'), Is.Empty);
            Assert.That(_output.ToString(), Is.EqualTo(Lines("Schedules returned: 1", "Schedules with JSON text: " + (scenario < 2 ? 1 : 0), "Schedules with legacy arrays: " + (scenario < 2 ? 0 : 1))));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void ExampleDistinguishesAbsentAndEmptyData(int shape)
        {
            _handler.Json = new[] { "{}", "null", "{\"data\":null}", "{\"data\":[null]}", "{\"data\":[]}" }[shape];
            Assert.That(GetScheduleExample.Run(new[] { "get-schedule", ScheduleId }), Is.EqualTo(shape == 4 ? 0 : 1));
            Assert.That(_output.ToString(), Is.EqualTo(shape == 4 ? Lines("Schedules returned: 0", "Schedules with JSON text: 0", "Schedules with legacy arrays: 0") : Lines("The schedule could not be read.")));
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
        public void ExampleRejectsAmbiguousInput(int scenario)
        {
            var inputs = new[] { null, Array.Empty<string>(), new[] { "other", ScheduleId }, new[] { "get-schedule" }, new[] { "get-schedule", " " }, new[] { "get-schedule", "--async" }, new[] { "get-schedule", "." }, new[] { "get-schedule", ".." }, new[] { "get-schedule", "a\nb" }, new[] { "get-schedule", ScheduleId, "unexpected" } };
            Assert.That(GetScheduleExample.Run(inputs[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Test]
        public void ExampleHelpNeedsNoKey()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(GetScheduleExample.Run(new[] { "get-schedule", "--help" }), Is.Zero);
            Assert.That(_handler.Requests, Is.Zero);
        }

        [Test]
        public void ExampleMissingKeySendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(GetScheduleExample.Run(new[] { "get-schedule", ScheduleId }), Is.EqualTo(2));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExampleDoesNotPrintHttpErrors(bool asyncMode)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "private-diagnostic";
            var args = asyncMode ? new[] { "get-schedule", ScheduleId, "--async" } : new[] { "get-schedule", ScheduleId };
            Assert.That(GetScheduleExample.Run(args), Is.EqualTo(1));
            Assert.That(_output.ToString(), Is.EqualTo(Lines("The schedule could not be read.")));
        }

        private static string Lines(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }
        [TestCase(false)]
        [TestCase(true)]
        public void MixedRepresentationsRemainIndependent(bool asyncMode)
        {
            _handler.Json = "{\"data\":[{\"schedule\":\"2026-01-01T00:00:00.000Z\"},{\"schedule\":[\"2026-01-01T00:00:00Z\"]},{\"schedule\":null},{}]}";
            var actual = Read(asyncMode);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data[0].ScheduleJson, Is.EqualTo("2026-01-01T00:00:00.000Z"));
            Assert.That(actual.Item1.Data[1].ScheduleData[0].Type, Is.EqualTo(JTokenType.Date));
            Assert.That(actual.Item1.Data[1].ScheduleJson, Is.Null);
            Assert.That(actual.Item1.Data[2].ScheduleData, Is.Null);
            Assert.That(actual.Item1.Data[2].ScheduleJson, Is.Null);
            Assert.That(actual.Item1.Data[3].ScheduleData, Is.Null);
            Assert.That(actual.Item1.Data[3].ScheduleJson, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void EmptyAndBooleanBodiesMatchOriginalReader(int scenario)
        {
            _handler.Json = new[] { string.Empty, " \r\n ", "true", "false" }[scenario / 2];
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
            Assert.That(Serialize(actual.Item1), Is.EqualTo(Serialize(baseline.Item1)));
            Assert.That(Serialize(actual.Item2), Is.EqualTo(Serialize(baseline.Item2)));
        }
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SdkSerializersPreserveRequestWireOutput(int scenario)
        {
            _handler.Json = scenario < 2
                ? "{\"data\":[{\"name\":\"private-name\",\"schedule\":\"private-text\"}]}"
                : "{\"data\":[{\"name\":\"private-name\",\"schedule\":[false,0,{\"enabled\":true}]}]}";
            var model = Read(false).Item1.Data[0];
            var expected = new JObject { ["name"] = "private-name" };
            if (scenario >= 2) expected["schedule"] = new JArray(false, 0, new JObject { ["enabled"] = true });
            var actual = scenario % 2 == 0
                ? R4MeUtils.SerializeObjectToJson(model, (string[])null)
                : R4MeUtils.SerializeObjectToJson(model);
            Assert.That(JToken.DeepEquals(JObject.Parse(actual), expected), Is.True, actual);
        }
        private void AssertString(bool asyncMode, string text)
        {
            _handler.Json = new JObject { ["data"] = new JArray(new JObject { ["schedule"] = text, ["schedule_uid"] = ScheduleId }) }.ToString(Formatting.None);
            var result = Read(asyncMode);
            Assert.That(result.Item2, Is.Null, "The documented string must not be a deserialization failure.");
            Assert.That(result.Item1.Data.Single().ScheduleData, Is.Null);
            var property = typeof(Schedule).GetProperty("ScheduleJson");
            Assert.That(property, Is.Not.Null);
            Assert.That(property.GetValue(result.Item1.Data[0]), Is.EqualTo(text));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/schedules/" + ScheduleId));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.Body, Is.Null);
        }

        private Tuple<ScheduleList, ResultResponse> Read(bool asyncMode, bool original = false)
        {
            var manager = new OriginalReader();
            if (original) return manager.ReadOriginal(asyncMode);
            if (asyncMode) return manager.GetScheduleAsync(ScheduleId).GetAwaiter().GetResult();
            var response = manager.GetSchedule(ScheduleId, out var error);
            return Tuple.Create(response, error);
        }

        private static string Serialize(object value)
        {
            return JsonConvert.SerializeObject(value, new JsonSerializerSettings { ContractResolver = new DataContractResolver() });
        }

        private sealed class OriginalReader : SchedulesManagerV5
        {
            public OriginalReader() : base("unused")
            {
            }

            public Tuple<ScheduleList, ResultResponse> ReadOriginal(bool asyncMode)
            {
                var url = R4MEInfrastructureSettingsV5.Schedules + "/" + ScheduleId;
                if (asyncMode)
                {
                    var result = GetJsonObjectFromAPIAsync<ScheduleList>(new GenericParameters(), url, HttpMethodType.Get, null, true, false).GetAwaiter().GetResult();
                    return Tuple.Create(result.Item1, result.Item2);
                }
                var response = GetJsonObjectFromAPI<ScheduleList>(new GenericParameters(), url, HttpMethodType.Get, false, true, out var error);
                return Tuple.Create(response, error);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = "{\"data\":[]}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public string Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                return new HttpResponseMessage(Status) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Json)) };
            }
        }
    }
}