using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Locations;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V5AsyncErrorStatusTests
    {
        private const string Locations = "{\"items\":[{\"address_id\":42}],\"total_items_count\":1}";
        private const string JobId = "db359ae7-ae31-4f36-9ef2-5764fdd29f2a";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.LocationsList).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private ResponseHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new ResponseHandler();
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

        [TestCase("stream", "Response")]
        [TestCase("connection", "ErrorMessageContent")]
        [TestCase("string", "ErrorMessageContent")]
        [TestCase("bytes", "ErrorMessageContent")]
        public async Task FailurePreservesBody(string kind, string messageKey)
        {
            using var content = Content(kind, Locations);
            _handler.Response = new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = content };
            var manager = new LocationManagerV5("fixture");
            var response = await manager.GetLocationsListAsync(new LocationCombinedRequest { Page = 1 });
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2.Status, Is.False);
            Assert.That(response.Item2.Messages[messageKey], Is.EqualTo(new[] { Locations }));
        }

        [TestCase("stream", "Response")]
        [TestCase("connection", "ErrorMessageContent")]
        public async Task FailurePreservesPlainText(string kind, string messageKey)
        {
            const string body = "location lookup rejected";
            using var content = Content(kind, body);
            _handler.Response = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = content };
            var response = await new LocationManagerV5("fixture").GetLocationsListAsync(new LocationCombinedRequest());
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2.Status, Is.False);
            Assert.That(response.Item2.Messages[messageKey], Is.EqualTo(new[] { body }));
        }

        [TestCase("stream", false)]
        [TestCase("stream", true)]
        [TestCase("connection", false)]
        [TestCase("connection", true)]
        [TestCase("string", false)]
        [TestCase("string", true)]
        [TestCase("bytes", false)]
        [TestCase("bytes", true)]
        public async Task SuccessReturnsTypedLocations(string kind, bool asynchronous)
        {
            using var content = Content(kind, Locations);
            _handler.Response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            var manager = new LocationManagerV5("fixture");
            var request = new LocationCombinedRequest();
            if (asynchronous)
            {
                var response = await manager.GetLocationsListAsync(request);
                Assert.That(response.Item2, Is.Null);
                Assert.That(response.Item1.Items[0].AddressId, Is.EqualTo(42));
            }
            else
            {
                var response = manager.GetLocationsList(request, out var error);
                Assert.That(error, Is.Null);
                Assert.That(response.Items[0].AddressId, Is.EqualTo(42));
            }
            Assert.That(_handler.Requests, Is.EqualTo(1));
        }

        [TestCase("stream", false)]
        [TestCase("connection", true)]
        [TestCase("string", true)]
        [TestCase("bytes", true)]
        public async Task AcceptedVehicleJobKeepsStatusAndJobId(string kind, bool usesHttpStatus)
        {
            using var content = Content(kind, "{\"status\":false}");
            _handler.Response = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = content };
            _handler.Response.Headers.Location = new Uri("https://jobs.invalid/jobs/" + JobId);
            var response = await new VehicleManagerV5("fixture").RestoreVehiclesAsync(new[] { "fixture-id" });
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Status, Is.EqualTo(usesHttpStatus));
            Assert.That(response.Item1.IsSuccessStatusCode, Is.EqualTo(usesHttpStatus));
            Assert.That(response.Item1.StatusCode, Is.EqualTo(usesHttpStatus ? (int?)202 : null));
            Assert.That(response.Item3, Is.EqualTo(usesHttpStatus ? JobId : null));
        }

        [TestCase("stream", false)]
        [TestCase("connection", true)]
        [TestCase("string", true)]
        [TestCase("bytes", true)]
        public void SynchronousVehicleJobKeepsStatus(string kind, bool usesHttpStatus)
        {
            using var content = Content(kind, "{\"status\":false}");
            _handler.Response = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = content };
            var response = new VehicleManagerV5("fixture").RestoreVehicles(new[] { "fixture-id" }, out var error);
            Assert.That(error, Is.Null);
            Assert.That(response.Status, Is.EqualTo(usesHttpStatus));
            Assert.That(response.IsSuccessStatusCode, Is.EqualTo(usesHttpStatus));
            Assert.That(response.StatusCode, Is.EqualTo(usesHttpStatus ? (int?)202 : null));
        }

        [TestCase("stream", "Response")]
        [TestCase("connection", "ErrorMessageContent")]
        [TestCase("string", "ErrorMessageContent")]
        [TestCase("bytes", "ErrorMessageContent")]
        public void SynchronousFailurePreservesBody(string kind, string messageKey)
        {
            using var content = Content(kind, Locations);
            _handler.Response = new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = content };
            var response = new LocationManagerV5("fixture").GetLocationsList(new LocationCombinedRequest(), out var error);
            Assert.That(response, Is.Null);
            Assert.That(error.Status, Is.False);
            Assert.That(error.Messages[messageKey], Is.EqualTo(new[] { Locations }));
        }

        [Test]
        public async Task RejectedVehicleJobReturnsOnlyTheError()
        {
            const string body = "{\"status\":false}";
            using var content = Content("connection", body);
            _handler.Response = new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = content };
            _handler.Response.Headers.Location = new Uri("https://jobs.invalid/jobs/" + JobId);
            var response = await new VehicleManagerV5("fixture").RestoreVehiclesAsync(new[] { "fixture-id" });
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2.Status, Is.False);
            Assert.That(response.Item2.Messages["ErrorMessageContent"], Is.EqualTo(new[] { body }));
            Assert.That(response.Item3, Is.Null);
        }

        [TestCase("stream", null)]
        [TestCase("connection", JobId)]
        [TestCase("string", JobId)]
        [TestCase("bytes", JobId)]
        public async Task AcceptedJobWithUnreadableBodyPreservesExistingJobId(string kind, string expectedJobId)
        {
            using var content = Content(kind, "invalid JSON");
            _handler.Response = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = content };
            _handler.Response.Headers.Location = new Uri("https://jobs.invalid/jobs/" + JobId);
            var response = await new VehicleManagerV5("fixture").RestoreVehiclesAsync(new[] { "fixture-id" });
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2.Status, Is.False);
            Assert.That(response.Item3, Is.EqualTo(expectedJobId));
        }

        private static HttpContent Content(string kind, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            switch (kind)
            {
                case "stream": return new StreamContent(new MemoryStream(bytes));
                case "connection": return new HttpConnectionResponseContent(bytes);
                case "string": return new StringContent(body, Encoding.UTF8, "application/json");
                case "bytes": return new ByteArrayContent(bytes);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        // This name exercises the platform response path in older SDK versions.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            public HttpResponseMessage Response { get; set; }
            public int Requests { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                return Task.FromResult(Response);
            }
        }
    }
}
