using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleItemDetailsTests
    {
        private const string RouteId = "private-route.v1";
        private const string Envelope = "{\"data\":[{\"route_id\":\"private-route\",\"schedule_uid\":\"private-schedule\",\"member_id\":9007199254740991,\"vehicle_id\":\"private-vehicle\"},{\"route_id\":\"second-route\",\"member_id\":0}]}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteSchedules).GetLeftPart(UriPartial.Authority);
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
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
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
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task ReturnsTheDocumentedEnvelope(int scenario)
        {
            _handler.ContentShape = scenario / 2;
            var result = await Read(scenario % 2 != 0);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Data.Length, Is.EqualTo(2));
            var first = result.Item1.Data[0];
            Assert.That(first.RouteId, Is.EqualTo("private-route"));
            Assert.That(first.ScheduleUid, Is.EqualTo("private-schedule"));
            Assert.That(first.MemberId, Is.EqualTo(9007199254740991L));
            Assert.That(first.VehicleId, Is.EqualTo("private-vehicle"));
            Assert.That(first.ParametersCollection, Is.Not.Null);
            Assert.That(first.ConvertBooleansToInteger, Is.True);
            Assert.That(result.Item1.Data[1].MemberId, Is.Zero);
            Assert.That(result.Item1.Data[1].ScheduleUid, Is.Null);
            Assert.That(result.Item1.Data[1].VehicleId, Is.Null);
            AssertRequest(RouteId);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task LegacyMethodsKeepStatusOnlyBehavior(int scenario)
        {
            _handler.ContentShape = scenario / 2;
            var envelope = JObject.Parse(Envelope);
            envelope["status"] = false;
            envelope["status_code"] = 202;
            envelope["is_success_status_code"] = false;
            _handler.Json = envelope.ToString();
            var manager = new SchedulesManagerV5("fixture");
            StatusResponse status;
            ResultResponse error;
            if (scenario % 2 != 0)
            {
                var result = await manager.DeleteRouteScheduleItemsAsync(RouteId);
                status = result.Item1;
                error = result.Item2;
            }
            else status = manager.DeleteRouteScheduleItems(RouteId, out error);
            Assert.That(error, Is.Null);
            Assert.That(status.GetType(), Is.EqualTo(typeof(StatusResponse)));
            Assert.That(status.Status, Is.EqualTo(_handler.ContentShape != 0));
            Assert.That(status.StatusCode, Is.EqualTo(_handler.ContentShape == 0 ? 202 : 200));
            Assert.That(status.IsSuccessStatusCode, Is.EqualTo(_handler.ContentShape != 0));
            Assert.That(typeof(StatusResponse).GetProperty("Data"), Is.Null);
            AssertRequest(RouteId);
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
        public async Task EmptyAndMissingValuesStayDistinct(int scenario)
        {
            var shape = scenario / 2;
            _handler.Json = new[] { "{\"data\":[]}", "{}", "{\"data\":null}", "null", string.Empty, "{\"data\":[null]}", "{\"status\":true}" }[shape];
            _handler.ContentShape = scenario % 4;
            var result = await Read(scenario % 2 != 0);
            Assert.That(result.Item2, Is.Null);
            if (shape == 3 || shape == 4) Assert.That(result.Item1, Is.Null);
            else if (shape == 0) Assert.That(result.Item1.Data, Is.Empty);
            else if (shape == 5)
            {
                Assert.That(result.Item1.Data.Length, Is.EqualTo(1));
                Assert.That(result.Item1.Data[0], Is.Null);
            }
            else Assert.That(result.Item1.Data, Is.Null);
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
        [TestCase(18)]
        [TestCase(19)]
        public async Task InvalidBodiesUseExistingErrorBoundary(int scenario)
        {
            _handler.Json = new[] { "{\"data\":1}", "[]", "{invalid", "{} {}", "{\"data\":[{\"member_id\":\"invalid\"}]}" }[scenario / 4];
            _handler.ContentShape = scenario % 4 < 2 ? 0 : 3;
            var result = await Read(scenario % 2 != 0);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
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
        public async Task HttpFailuresCannotReturnScheduleDetails(int scenario)
        {
            _handler.Status = scenario < 8 ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound;
            _handler.ContentShape = scenario % 8 / 2;
            var result = await Read(scenario % 2 != 0);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            var key = _handler.ContentShape == 0 ? "Response" : "ErrorMessageContent";
            Assert.That(result.Item2.Messages.Keys, Is.EquivalentTo(new[] { key }));
            Assert.That(result.Item2.Messages[key], Is.EqualTo(new[] { Envelope }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CallerEncodedIdentifierIsPreserved(bool asynchronous)
        {
            var encoded = Uri.EscapeDataString("private-route.v1 /?#+%東京");
            var result = await Read(asynchronous, encoded);
            Assert.That(result.Item2, Is.Null);
            AssertRequest(encoded);
        }

        private async Task<Tuple<RouteScheduleList, ResultResponse>> Read(bool asynchronous, string routeId = RouteId)
        {
            var manager = new SchedulesManagerV5("fixture");
            if (asynchronous) return await manager.DeleteRouteScheduleItemsWithDetailsAsync(routeId);
            var result = manager.DeleteRouteScheduleItemsWithDetails(routeId, out var error);
            return Tuple.Create(result, error);
        }

        private void AssertRequest(string routeId)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/route-schedules/" + routeId + "/items"));
            Assert.That(_handler.Uri.Query.Trim('?', '&'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(JObject.Parse(_handler.Body).Properties(), Is.Empty);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = Envelope;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int ContentShape { get; set; }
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
                MediaType = request.Content.Headers.ContentType?.MediaType;
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(Json);
                HttpContent content;
                switch (ContentShape)
                {
                    case 0: content = new StreamContent(new MemoryStream(bytes)); break;
                    case 1: content = new StringContent(Json); break;
                    case 2: content = new ByteArrayContent(bytes); break;
                    default: content = new HttpConnectionResponseContent(bytes); break;
                }
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // An in-memory stand-in for the existing transport's connection-content branch.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}