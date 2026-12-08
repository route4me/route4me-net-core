using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class StopDetectionTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;
        private BodyCapture capture;
        private StopDetectionManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new AssessmentRecordingHandler();
            capture = new BodyCapture(handler);
            Route4MeConfig.HttpMessageHandlerFactory = () => capture;
            manager = new StopDetectionManager("synthetic-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PostsBareTraceAndReturnsStopRows(bool useAsync)
        {
            const long wideInteger = 9007199254740993L;
            const decimal coordinate = 0.1234567890123456789012345678m;
            var payload = new JObject
            {
                ["vehicle_median_int"] = 0,
                ["trace"] = new JArray(new JArray(coordinate, -0.5m, wideInteger, 0),
                                      new JArray(0, 1.5m, 5, wideInteger)),
                ["max_distance"] = wideInteger,
                ["future_setting"] = new JObject { ["label"] = "é" }
            };
            string before = payload.ToString(Formatting.None);
            handler.Body = """
                {
                  "stops":[
                    {"index":0,"stop_duration":123,"timestamp":9007199254740993,"timestamp_next":9007199254740995,
                     "point":[0.1234567890123456789012345678,-0.5],"future_stop":{"flags":[false,7]}},
                    {"index":1,"timestamp_next":null}],
                  "future_response":"2026-01-01T00:00:00Z"
                }
                """;

            var result = useAsync ? await manager.DetectStopsAsync(payload) : manager.DetectStops(payload);
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/stops/detect"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(capture.Accept, Is.EqualTo("application/json"));
            Assert.That(capture.ContentType, Is.EqualTo("application/json; charset=utf-8"));
            Assert.That(capture.RequestBody, Is.EqualTo(before));
            Assert.That(payload.ToString(Formatting.None), Is.EqualTo(before));
            Assert.That(handler.Calls, Is.EqualTo(1));

            var stops = (JArray)result["stops"];
            Assert.That(stops.Count, Is.EqualTo(2));
            var first = stops[0];
            Assert.That((long)first["index"], Is.Zero);
            Assert.That((long)first["stop_duration"], Is.EqualTo(123));
            Assert.That(first["timestamp"].Type, Is.EqualTo(JTokenType.Integer));
            Assert.That((long)first["timestamp"], Is.EqualTo(wideInteger));
            Assert.That((long)first["timestamp_next"], Is.EqualTo(9007199254740995L));
            Assert.That(((JValue)first["point"][0]).Value, Is.TypeOf<decimal>());
            Assert.That((decimal)first["point"][0], Is.EqualTo(coordinate));
            Assert.That((decimal)first["point"][1], Is.EqualTo(-0.5m));
            Assert.That((bool)first["future_stop"]["flags"][0], Is.False);
            Assert.That((long)stops[1]["index"], Is.EqualTo(1));
            Assert.That(stops[1]["timestamp_next"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(result["future_response"].Type, Is.EqualTo(JTokenType.String));
        }

        [Test]
        public void EmptyTraceAndEmptyStopsRemainEmpty()
        {
            handler.Body = """{"stops":[]}""";
            var result = manager.DetectStops(new JObject { ["trace"] = new JArray() });
            Assert.That(capture.RequestBody, Is.EqualTo("""{"trace":[]}"""));
            Assert.That(((JArray)result["stops"]).Count, Is.Zero);
        }

        [Test]
        public void SparseObjectsRemainSparse()
        {
            handler.Body = """{"future_response":false}""";
            var result = manager.DetectStops(new JObject());
            Assert.That(capture.RequestBody, Is.EqualTo("{}"));
            Assert.That(result.ContainsKey("stops"), Is.False);
            Assert.That((bool)result["future_response"], Is.False);
        }

        [Test]
        public void RejectsNullTraceObjectBeforeSending()
        {
            Assert.Throws<ArgumentNullException>(() => manager.DetectStops(null));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.BadRequest)]
        public void SurfacesHttpFailureWithoutRetry(HttpStatusCode status)
        {
            handler.Status = status;
            handler.Body = "not JSON";
            Assert.Throws<HttpRequestException>(() => manager.DetectStops(new JObject()));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("not JSON")]
        public void SurfacesInvalidResponse(string body)
        {
            handler.Body = body;
            Assert.Catch<JsonException>(() => manager.DetectStops(new JObject()));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void HonorsCallerCancellation()
        {
            var cancelled = new CancellationToken(canceled: true);
            Assert.CatchAsync<OperationCanceledException>(async () => { await manager.DetectStopsAsync(new JObject(), cancelled); });
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public async Task ExampleSubmitsTraceWithIntegerSlotsAndLeavesInputIndependent()
        {
            var trace = new JArray { new JArray(1.25m, -2.5m, 17L, 9007199254740993L) };
            handler.Body = """{"stops":[]}""";
            var result = await StopDetectionExample.DetectAsync("synthetic-key", 8, trace, 20);

            Assert.That(capture.RequestBody, Is.EqualTo("""{"vehicle_median_int":8,"trace":[[1.25,-2.5,17,9007199254740993]],"max_distance":20}"""));
            Assert.That(trace.Parent, Is.Null);
            Assert.That(result["stops"].Type, Is.EqualTo(JTokenType.Array));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [TestCase(FloatParseHandling.Double, typeof(double))]
        [TestCase(FloatParseHandling.Decimal, typeof(decimal))]
        public void ReportSettingsKeepsCallerConfiguredNumberHandling(FloatParseHandling handling, Type expectedType)
        {
            handler.Body = """{"future_setting":0.125}""";
            var previousSettings = JsonConvert.DefaultSettings;
            try
            {
                JsonConvert.DefaultSettings = () => new JsonSerializerSettings { FloatParseHandling = handling };
                using (var settings = new OperationalAssessmentReportSettingsManager("synthetic-key"))
                {
                    var result = settings.CreateOrUpdateReportSettings(new JObject());
                    Assert.That(((JValue)result["future_setting"]).Value.GetType(), Is.EqualTo(expectedType));
                }
            }
            finally
            {
                JsonConvert.DefaultSettings = previousSettings;
            }
        }

        private sealed class BodyCapture : DelegatingHandler
        {
            public BodyCapture(HttpMessageHandler innerHandler) : base(innerHandler) { }

            public string RequestBody { get; private set; }
            public string ContentType { get; private set; }
            public string Accept { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequestBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                ContentType = request.Content.Headers.ContentType?.ToString();
                Accept = request.Headers.Accept.ToString();
                return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
