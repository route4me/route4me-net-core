using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Locations;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V5WriteResponseDisposalTests
    {
        private const int ExpectedFinalDisposals = 0;
        private const string VehicleId = "0123456789ABCDEF0123456789ABCDEF";
        private const string JobId = "db359ae7-ae31-4f36-9ef2-5764fdd29f2a";
        private const string Locations = "{\"items\":[{\"address_id\":42}],\"total_items_count\":1}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.LocationsList).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private int _previousRetryCount;
        private TimeSpan _previousDelay;
        private bool _previousCircuitBreaker;
        private ResponseHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousRetryCount = Route4MeConfig.RetryCount;
            _previousDelay = Route4MeConfig.RetryInitialDelay;
            _previousCircuitBreaker = Route4MeConfig.EnableCircuitBreaker;
            Route4MeConfig.RetryCount = 0;
            Route4MeConfig.RetryInitialDelay = TimeSpan.Zero;
            Route4MeConfig.EnableCircuitBreaker = false;
            _handler = new ResponseHandler();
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
            if (_handler.Response?.DisposeCalls == 0) _handler.Response.Dispose();
            _handler.Dispose();
            Route4MeConfig.RetryCount = _previousRetryCount;
            Route4MeConfig.RetryInitialDelay = _previousDelay;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuitBreaker;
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
        public async Task PublicWriteOwnsFinalResponse(int scenario)
        {
            var operation = scenario / 4;
            var asynchronous = scenario % 2 != 0;
            var failure = scenario % 4 >= 2;
            var body = failure ? "fixture rejected" : operation == 0 ? Locations
                : operation == 1 ? "{\"data\":[{\"route_id\":\"fixture-route\",\"schedule_uid\":\"fixture-schedule\"}]}"
                : "{\"vehicle_id\":\"" + VehicleId + "\"}";
            SetResponse(body, failure ? HttpStatusCode.BadRequest : HttpStatusCode.OK);
            var result = await CallPublic(operation, asynchronous);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method.Method, Is.EqualTo(new[] { "POST", "PUT", "DELETE", "PATCH" }[operation]));
            if (failure)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
                Assert.That(result.Item2.Messages["ErrorMessageContent"], Is.EqualTo(new[] { body }));
            }
            else
            {
                Assert.That(result.Item2, Is.Null);
                Assert.That(result.Item1, Is.Not.Null);
                Assert.That(R4MeUtils.SerializeObjectToJson(result.Item1, true), Does.Contain(operation == 0 ? "42" : operation == 1 ? "fixture-schedule" : VehicleId));
            }
            AssertOwnership();
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task NullAndMalformedResultsStillReleaseOwner(bool asynchronous, bool malformed)
        {
            SetResponse(malformed ? "invalid JSON" : "null");
            var result = await CallPublic(0, asynchronous);
            Assert.That(result.Item1, Is.Null);
            if (malformed)
            {
                Assert.That(result.Item2.Status, Is.False);
                Assert.That(result.Item2.Messages["Error"], Is.Not.Empty);
            }
            else Assert.That(result.Item2, Is.Null);
            AssertOwnership();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task AcceptedJobPreservesStatusAndId(bool malformed)
        {
            SetResponse(malformed ? "invalid JSON" : "{\"status\":false}", HttpStatusCode.Accepted);
            _handler.Response.Headers.Location = new Uri("https://jobs.invalid/jobs/" + JobId);
            var result = await new VehicleManagerV5("unused").RestoreVehiclesAsync(new[] { VehicleId });
            Assert.That(result.Item3, Is.EqualTo(JobId));
            if (malformed)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(result.Item2, Is.Null);
                Assert.That(result.Item1.Status, Is.True);
                Assert.That(result.Item1.IsSuccessStatusCode, Is.True);
                Assert.That(result.Item1.StatusCode, Is.EqualTo(202));
            }
            AssertOwnership();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RawStringRemainsMaterialized(bool asynchronous)
        {
            const string body = "fixture raw response — café";
            SetResponse(body);
            var manager = new ProbeManager();
            Tuple<string, ResultResponse> result;
            if (asynchronous) result = await manager.ReadRawAsync();
            else
            {
                var text = manager.GetStringResponseFromAPI(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, HttpMethodType.Post, out var error);
                result = Tuple.Create(text, error);
            }
            Assert.That(result.Item1, Is.EqualTo(body));
            Assert.That(result.Item2, Is.Null);
            AssertOwnership();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SuppliedRequestContentRemainsCallerOwned(bool asynchronous)
        {
            SetResponse("{\"status\":true}");
            using (var content = new ObservedContent("{\"fixture\":true}"))
            {
                var manager = new ProbeManager();
                ResultResponse error;
                if (asynchronous)
                {
                    var result = await manager.WithContentAsync(content);
                    error = result.Item2;
                    Assert.That(result.Item1.Status, Is.True);
                }
                else
                {
                    var result = manager.GetJsonObjectFromAPI<StatusResponse>(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, HttpMethodType.Post, content, out error);
                    Assert.That(result.Status, Is.True);
                }
                Assert.That(error, Is.Null);
                Assert.That(_handler.RequestContent, Is.SameAs(content));
                Assert.That(content.DisposeCalls, Is.Zero);
                Assert.That(await content.ReadAsStringAsync(), Is.EqualTo("{\"fixture\":true}"));
                AssertOwnership();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SendFailureDoesNotOwnAnUnreturnedResponse(bool asynchronous)
        {
            SetResponse(Locations);
            _handler.FailEverySend = true;
            var result = await CallPublic(0, asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages["Error"], Is.Not.Empty);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Response.DisposeCalls, Is.Zero);
            Assert.That(((ObservedContent)_handler.Response.Content).DisposeCalls, Is.Zero);
        }

        [Test]
        public async Task RetryBeforeAnyResponseKeepsFinalOwnership()
        {
            SetResponse(Locations);
            Route4MeConfig.RetryCount = 1;
            _handler.FailFirstSend = true;
            var result = await CallPublic(0, true);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item2, Is.Null);
            Assert.That(_handler.Requests, Is.EqualTo(2));
            AssertOwnership();
        }

        private async Task<Tuple<object, ResultResponse>> CallPublic(int operation, bool asynchronous)
        {
            if (operation == 0)
            {
                var manager = new LocationManagerV5("unused");
                if (asynchronous)
                {
                    var result = await manager.GetLocationsListAsync(new LocationCombinedRequest());
                    return Tuple.Create<object, ResultResponse>(result.Item1, result.Item2);
                }
                var response = manager.GetLocationsList(new LocationCombinedRequest(), out var error);
                return Tuple.Create<object, ResultResponse>(response, error);
            }
            if (operation == 1)
            {
                var manager = new SchedulesManagerV5("unused");
                var request = new RouteSchedule { RouteId = "fixture-route", ScheduleUid = "fixture-schedule" };
                if (asynchronous)
                {
                    var result = await manager.UpdateRouteScheduleAsync("fixture-route", request);
                    return Tuple.Create<object, ResultResponse>(result.Item1, result.Item2);
                }
                var response = manager.UpdateRouteSchedule("fixture-route", request, out var error);
                return Tuple.Create<object, ResultResponse>(response, error);
            }
            var vehicles = new VehicleManagerV5("unused");
            if (operation == 2)
            {
                if (asynchronous)
                {
                    var result = await vehicles.DeleteVehicleAsync(VehicleId);
                    return Tuple.Create<object, ResultResponse>(result.Item1, result.Item2);
                }
                var response = vehicles.DeleteVehicle(VehicleId, out var error);
                return Tuple.Create<object, ResultResponse>(response, error);
            }
            var vehicle = new Vehicle { VehicleId = VehicleId };
            if (asynchronous)
            {
                var result = await vehicles.UpdateVehicleAsync(vehicle);
                return Tuple.Create<object, ResultResponse>(result.Item1, result.Item2);
            }
            var updated = vehicles.UpdateVehicle(vehicle, out var updateError);
            return Tuple.Create<object, ResultResponse>(updated, updateError);
        }

        private void SetResponse(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            _handler.Response = new ObservedResponse(status) { Content = new ObservedContent(body) };
        }

        private void AssertOwnership()
        {
            var response = _handler.Response;
            var content = (ObservedContent)response.Content;
            TestContext.WriteLine("Final response/content dispose calls before fixture cleanup: " + response.DisposeCalls + "/" + content.DisposeCalls);
            Assert.That(response.DisposeCalls, Is.EqualTo(ExpectedFinalDisposals));
            Assert.That(content.DisposeCalls, Is.EqualTo(ExpectedFinalDisposals));
        }

        private sealed class ProbeManager : Route4MeManagerBase
        {
            public ProbeManager() : base("unused")
            {
            }

            public async Task<Tuple<string, ResultResponse>> ReadRawAsync()
            {
                var result = await GetJsonObjectFromAPIAsync<string>(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, HttpMethodType.Post, null, false, true);
                return Tuple.Create(result.Item1, result.Item2);
            }

            public async Task<Tuple<StatusResponse, ResultResponse>> WithContentAsync(HttpContent content)
            {
                var result = await GetJsonObjectFromAPIAsync<StatusResponse>(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, HttpMethodType.Post, content, false, false);
                return Tuple.Create(result.Item1, result.Item2);
            }
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            public ObservedResponse Response { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public HttpContent RequestContent { get; private set; }
            public bool FailEverySend { get; set; }
            public bool FailFirstSend { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                RequestContent = request.Content;
                if (FailEverySend) throw new InvalidOperationException("fixture send failure");
                if (FailFirstSend && Requests == 1) throw new HttpRequestException("fixture retry before response");
                return Task.FromResult<HttpResponseMessage>(Response);
            }
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status) : base(status)
            {
            }

            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }

        private sealed class ObservedContent : ByteArrayContent
        {
            public ObservedContent(string body) : base(Encoding.UTF8.GetBytes(body))
            {
            }

            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }
    }
}