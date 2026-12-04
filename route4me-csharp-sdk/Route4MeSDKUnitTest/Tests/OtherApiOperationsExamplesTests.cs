using System;
using System.Collections;
using System.IO;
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
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OtherApiOperationsExamplesTests
    {
        private string _previousApiKey;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _origin;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _origin = new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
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
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BatchDeletePreservesIdsAndSynchronousResponse(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            var ids = new[] { "order-one", "order+two&3" };
            var result = OtherApiOperationsExamples.BatchDeleteOrders(ids, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result, Is.TypeOf<StatusResponse>());
            Assert.That(result.Status, Is.True);
            AssertRequest("/orders-platform/batch-delete", "{\"order_ids\":[\"order-one\",\"order+two&3\"]}");
            Assert.That(ids, Is.EqualTo(new[] { "order-one", "order+two&3" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MasterRoutePreservesExplicitServerSyncChoice(bool sync)
        {
            _handler.ResponseBody = "{\"status\":true,\"data\":{\"route_id\":\"master-one\",\"route_name\":\"Master fixture\",\"schedule_uid\":\"schedule-one\"}}";
            var result = OtherApiOperationsExamples.CreateMasterRoute("existing-route", "Master fixture", sync, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result.Status, Is.True);
            Assert.That(result.Data.RouteId, Is.EqualTo("master-one"));
            Assert.That(result.Data.RouteName, Is.EqualTo("Master fixture"));
            Assert.That(result.Data.ScheduleUid, Is.EqualTo("schedule-one"));
            string syncJson = sync ? "true" : "false";
            AssertRequest("/recurring-routes/master-routes", "{\"route_id\":\"existing-route\",\"route_name\":\"Master fixture\",\"sync\":" + syncJson + "}");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProfilePreservesExplicitDefaultChoice(bool isDefault)
        {
            string defaultJson = isDefault ? "true" : "false";
            _handler.ResponseBody = "{\"data\":{\"optimization_profile_id\":\"profile-one\",\"profile_name\":\"Profile fixture\",\"is_default\":" + defaultJson + "}}";
            var result = OtherApiOperationsExamples.CreateOptimizationProfile("Profile fixture", isDefault, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result.OptimizationProfileId, Is.EqualTo("profile-one"));
            Assert.That(result.ProfileName, Is.EqualTo("Profile fixture"));
            Assert.That(result.IsDefault, Is.EqualTo(isDefault));
            AssertRequest("/optimization-profiles", "{\"profile_name\":\"Profile fixture\",\"is_default\":" + defaultJson + "}");
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void HttpErrorsKeepTheirResultResponse(int operation, bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ResponseBody = "{\"status\":true,\"data\":{\"optimization_profile_id\":\"not-created\"}}";
            Assert.That(Invoke(operation, out var error), Is.Null);
            Assert.That(error, Is.Not.Null);
            Assert.That(error.Status, Is.False);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeleteAcknowledgementKeepsExistingHttpSemantics(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            _handler.ResponseBody = "{\"status\":false}";
            var result = OtherApiOperationsExamples.BatchDeleteOrders(new[] { "order-one" }, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result.Status, Is.EqualTo(connectionContent));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void QueuedMasterCreationCanHaveNoData(bool connectionContent)
        {
            _handler.ConnectionContent = connectionContent;
            _handler.Status = HttpStatusCode.Accepted;
            _handler.ResponseBody = "{\"status\":true,\"data\":null}";
            var result = OtherApiOperationsExamples.CreateMasterRoute("existing-route", "Master fixture", false, out var error);
            Assert.That(error, Is.Null);
            Assert.That(result.Status, Is.True);
            Assert.That(result.Data, Is.Null);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [Test]
        public void MissingProfileDataRemainsMissing()
        {
            _handler.ResponseBody = "{\"data\":null}";
            Assert.That(OtherApiOperationsExamples.CreateOptimizationProfile("Profile fixture", false, out var error), Is.Null);
            Assert.That(error, Is.Null);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void InvalidInputsDoNotSendARequest(int scenario)
        {
            TestDelegate[] calls =
            {
                () => OtherApiOperationsExamples.BatchDeleteOrders(null, out _),
                () => OtherApiOperationsExamples.BatchDeleteOrders(Array.Empty<string>(), out _),
                () => OtherApiOperationsExamples.BatchDeleteOrders(new[] { "" }, out _),
                () => OtherApiOperationsExamples.BatchDeleteOrders(new[] { "order-one", " " }, out _),
                () => OtherApiOperationsExamples.CreateMasterRoute(null, "Name", false, out _),
                () => OtherApiOperationsExamples.CreateMasterRoute("route", " ", false, out _),
                () => OtherApiOperationsExamples.CreateOptimizationProfile(null, false, out _),
                () => OtherApiOperationsExamples.CreateOptimizationProfile(" ", true, out _)
            };
            Assert.Throws<ArgumentException>(calls[scenario]);
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void MissingCredentialsDoNotSendARequest(int operation)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.Throws<InvalidOperationException>(() => Invoke(operation, out _));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void ExistingBatchDeleteReturnTypesRemainDistinct()
        {
            Assert.That(typeof(OrderManagerV5).GetMethod(nameof(OrderManagerV5.BatchDelete)).ReturnType, Is.EqualTo(typeof(StatusResponse)));
            Assert.That(typeof(OrderManagerV5).GetMethod(nameof(OrderManagerV5.BatchDeleteAsync)).ReturnType,
                Is.EqualTo(typeof(Task<Tuple<Route4MeSDKLibrary.DataTypes.V5.AsyncStatusResponse, ResultResponse>>)));
        }

        private static object Invoke(int operation, out ResultResponse error)
        {
            if (operation == 0) return OtherApiOperationsExamples.BatchDeleteOrders(new[] { "order-one" }, out error);
            if (operation == 1) return OtherApiOperationsExamples.CreateMasterRoute("existing-route", "Master fixture", false, out error);
            return OtherApiOperationsExamples.CreateOptimizationProfile("Profile fixture", false, out error);
        }

        private void AssertRequest(string suffix, string body)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0" + suffix));
            Assert.That(_handler.Uri.Host, Is.EqualTo("wh.route4me.com"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.ContentType, Is.EqualTo("application/json"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(Array.FindAll(query.AllKeys, key => !string.IsNullOrEmpty(key)), Is.Empty);
            Assert.That(JToken.DeepEquals(JObject.Parse(_handler.RequestBody), JObject.Parse(body)), Is.True, _handler.RequestBody);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{\"status\":true}";
            public bool ConnectionContent { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }
            public string ContentType { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                ContentType = request.Content?.Headers.ContentType?.MediaType;
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(ResponseBody);
                HttpContent content = ConnectionContent
                    ? new HttpConnectionResponseContent(bytes)
                    : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the SDK's platform-content branch without a live connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}