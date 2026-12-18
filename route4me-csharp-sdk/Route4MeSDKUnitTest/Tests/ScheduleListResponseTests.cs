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
#if SCHEDULE_LIST_EXAMPLE_INTEGRATION
using Route4MeSDK.Examples;
#endif
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleListResponseTests
    {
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

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void CanonicalCollectionTextPreserved(int scenario)
        {
            var text = new[] { "{\"enabled\":true,\"mode\":\"daily\",\"daily\":{\"every\":2}}", string.Empty, "2026-01-01T00:00:00.000Z", "not an inner JSON document" }[scenario / 2];
            _handler.Json = new JObject { ["data"] = new JArray(new JObject { ["schedule"] = text, ["name"] = "synthetic-name", ["schedule_uid"] = "synthetic-id", ["root_member_id"] = 9007199254740991L }) }.ToString(Formatting.None);
            var actual = Read(scenario % 2 != 0);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data, Has.Length.EqualTo(1));
            var item = actual.Item1.Data[0];
            Assert.That(item.ScheduleJson, Is.EqualTo(text));
            Assert.That(item.ScheduleData, Is.Null);
            Assert.That(item.Name, Is.EqualTo("synthetic-name"));
            Assert.That(item.ScheduleUid, Is.EqualTo("synthetic-id"));
            Assert.That(item.RootMemberId, Is.EqualTo(9007199254740991L));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MixedCollectionRepresentations(bool asyncMode)
        {
            _handler.Json = "{\"data\":[{\"schedule\":\"{}\"},{\"schedule\":[false,0]},{\"schedule\":null},{}]}";
            var actual = Read(asyncMode);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(actual.Item1.Data, Has.Length.EqualTo(4));
            Assert.That(actual.Item1.Data[0].ScheduleJson, Is.EqualTo("{}"));
            Assert.That(actual.Item1.Data[0].ScheduleData, Is.Null);
            Assert.That(actual.Item1.Data[1].ScheduleJson, Is.Null);
            Assert.That(actual.Item1.Data[1].ScheduleData.ToString(Formatting.None), Is.EqualTo("[false,0]"));
            foreach (var item in actual.Item1.Data.Skip(2))
            {
                Assert.That(item.ScheduleJson, Is.Null);
                Assert.That(item.ScheduleData, Is.Null);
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
        public void OriginalBodiesRemainCompatible(int scenario)
        {
            _handler.Json = new[] { "{}", "null", "{\"data\":null}", "{\"data\":[]}", "{\"data\":[null,{}, {\"schedule\":null}]}", string.Empty, "true", "{\"data\":[{\"name\":\"2026-01-01T00:00:00Z\",\"schedule_uid\":\"synthetic-id\",\"root_member_id\":9007199254740991,\"advance_interval\":0,\"advance_schedule_interval_days\":2,\"schedule_blacklist\":[\"2026-01-01T00:00:00Z\"],\"timezone\":\"UTC\",\"schedule\":[{\"date\":\"2026-01-01T00:00:00Z\",\"enabled\":false},null,[]]},{\"schedule\":[]}]}" }[scenario / 2];
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
            Assert.That(Serialize(actual.Item1), Is.EqualTo(Serialize(baseline.Item1)));
            Assert.That(Serialize(actual.Item2), Is.EqualTo(Serialize(baseline.Item2)));
            if (scenario >= 14)
            {
                Assert.That(actual.Item2, Is.Null);
                Assert.That(actual.Item1.Data[0].ScheduleData[0]["date"].Type, Is.EqualTo(baseline.Item1.Data[0].ScheduleData[0]["date"].Type));
                Assert.That(actual.Item1.Data[0].ParametersCollection, Is.Not.Null);
                Assert.That(actual.Item1.Data[0].ConvertBooleansToInteger, Is.True);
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
        public void InvalidBodiesRetainErrorContract(int scenario)
        {
            _handler.Json = new[] { "{\"data\":[{\"schedule\":{}}]}", "{\"data\":[{\"schedule\":1}]}", "{\"data\":[{\"schedule\":true}]}", "{\"data\":[", "{} {}", "{\"data\":1}" }[scenario / 2];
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
        public void HttpFailureMatchesOriginal(int scenario)
        {
            _handler.Status = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.Json = "{\"data\":[{\"schedule\":\"{}\"}]}";
            var baseline = Read(scenario % 2 != 0, true);
            var actual = Read(scenario % 2 != 0);
            Assert.That(actual.Item1, Is.Null);
            Assert.That(actual.Item2, Is.Not.Null);
            Assert.That(Serialize(actual.Item2), Is.EqualTo(Serialize(baseline.Item2)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RequestShapeRemainsUnchanged(bool asyncMode)
        {
            var actual = Read(asyncMode);
            Assert.That(actual.Item2, Is.Null);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/schedules"));
            Assert.That(_handler.Uri.Query.TrimStart('?', '&'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.Body, Is.Null);
        }

#if SCHEDULE_LIST_EXAMPLE_INTEGRATION
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void PinnedListExampleUsesCollectionReader(int scenario)
        {
            _handler.Json = "{\"data\":[{\"schedule_uid\":\"synthetic-id\",\"name\":\"synthetic-name\",\"schedule\":\"{\\\"enabled\\\":true}\"}]}";
            if (scenario >= 2) _handler.Status = HttpStatusCode.BadRequest;
            var args = scenario % 2 == 0 ? new[] { "schedules", "list" } : new[] { "schedules", "list", "--async" };
            Assert.That(SchedulesListExample.Run(args), Is.EqualTo(scenario < 2 ? 0 : 1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/schedules"));
            Assert.That(_handler.Body, Is.Null);
            Assert.That(_output.ToString(), Does.Contain(scenario < 2 ? "Received 1 schedules." : "Unable to list schedules."));
            Assert.That(_output.ToString(), Does.Not.Contain("enabled"));
        }
#endif

        private Tuple<ScheduleList, ResultResponse> Read(bool asyncMode, bool original = false)
        {
            var manager = new OriginalReader();
            if (original) return manager.ReadOriginal(asyncMode);
            if (asyncMode) return manager.GetSchedulesListAsync().GetAwaiter().GetResult();
            var response = manager.GetSchedulesList(out var error);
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
                var url = R4MEInfrastructureSettingsV5.Schedules;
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