using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyWriteResponseDisposalTests
    {
        private const string Payload = "{\"result\":\"OK\",\"affected\":1,\"data\":{\"order_custom_field_id\":4102444800,\"order_custom_field_name\":\"fixture-name\"}}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.MainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private ResponseHandler _handler;

        public static IEnumerable<TestCaseData> PublicCases()
        {
            for (int verb = 0; verb < 3; verb++)
                for (int mode = 0; mode < 2; mode++)
                    for (int body = 0; body < 4; body++)
                        yield return new TestCaseData(verb, mode, body).SetName($"Public_{verb}_{mode}_{body}");
        }

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new ResponseHandler();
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
            _handler.Response?.Dispose();
            _handler.Dispose();
        }

        [TestCaseSource(nameof(PublicCases))]
        public async Task PublicWritesDisposeTheFinalResponse(int verb, int mode, int body)
        {
            SetResponse(new[] { Payload, "{\"errors\":[\"fixture rejection\"]}", "{", "null" }[body], body == 1 ? HttpStatusCode.BadRequest : HttpStatusCode.OK);
            var result = await Invoke(verb, mode != 0);
            if (body == 0)
            {
                Assert.That(result.Item1.Result, Is.EqualTo("OK"));
                Assert.That(result.Item1.Data.OrderCustomFieldId, Is.EqualTo(4102444800L));
                Assert.That(result.Item2, Is.Empty);
            }
            else
            {
                Assert.That(result.Item1, Is.Null);
                if (body == 1) Assert.That(result.Item2, Is.EqualTo("fixture rejection"));
                else if (body == 2) Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
                else Assert.That(result.Item2, Is.Empty);
            }
            AssertRequest(verb == 0 ? HttpMethod.Post : verb == 1 ? HttpMethod.Put : HttpMethod.Delete, "/api.v4/order_custom_user_fields.php");
            AssertOwned();
        }

        [TestCase(0, 0, TestName = "DataContract_0_0")]
        [TestCase(0, 1, TestName = "DataContract_0_1")]
        [TestCase(1, 0, TestName = "DataContract_1_0")]
        [TestCase(1, 1, TestName = "DataContract_1_1")]
        public async Task DataContractResponsesKeepValuesAndErrors(int mode, int body)
        {
            SetResponse(body == 0 ? "{\"territory_id\":\"fixture-zone\"}" : "{");
            var manager = new Route4MeManager(string.Empty);
            AvoidanceZone value;
            string error;
            if (mode != 0)
            {
                var result = await manager.AddAvoidanceZoneAsync(new AvoidanceZoneParameters());
                value = result.Item1;
                error = result.Item2;
            }
            else value = manager.AddAvoidanceZone(new AvoidanceZoneParameters(), out error);
            if (body == 0)
            {
                Assert.That(value.TerritoryId, Is.EqualTo("fixture-zone"));
                Assert.That(error, Is.Empty);
            }
            else
            {
                Assert.That(value, Is.Null);
                Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
            AssertRequest(HttpMethod.Post, new Uri(R4MEInfrastructureSettings.Avoidance).AbsolutePath);
            AssertOwned();
        }

        [TestCase(0, TestName = "Raw_0")]
        [TestCase(1, TestName = "Raw_1")]
        public async Task RawResponsesAreMaterializedBeforeDisposal(int mode)
        {
            SetResponse("raw fixture Ω");
            var manager = new Route4MeManager(string.Empty);
            var parameters = new GeocodingParameters { Addresses = "fixture address", ExportFormat = "json" };
            string value;
            string error;
            if (mode != 0)
            {
                var result = await manager.BatchGeocodingAsync(parameters);
                value = result.Item1;
                error = result.Item2;
            }
            else value = manager.BatchGeocoding(parameters, out error);
            Assert.That(value, Is.EqualTo("raw fixture Ω"));
            Assert.That(error, Is.Empty);
            AssertRequest(HttpMethod.Post, "/api/geocoder.php");
            AssertOwned();
        }

        [Test]
        public async Task CallerOwnedRequestContentRemainsUsable()
        {
            SetResponse("{\"territory_id\":\"fixture-zone\"}");
            using (var content = new ObservedContent("{\"fixture\":true}"))
            {
                var manager = new Route4MeManager(string.Empty);
                var result = manager.GetJsonObjectFromAPI<AvoidanceZone>(new GenericParameters(), R4MEInfrastructureSettings.Avoidance, HttpMethodType.Put, content, out var error);
                Assert.That(result.TerritoryId, Is.EqualTo("fixture-zone"));
                Assert.That(error, Is.Empty);
                Assert.That(_handler.RequestContent, Is.SameAs(content));
                Assert.That(content.DisposeCalls, Is.Zero);
                Assert.That(await content.ReadAsStringAsync(), Is.EqualTo("{\"fixture\":true}"));
                AssertOwned();
            }
        }

        [TestCase(0, TestName = "SendFailure_0")]
        [TestCase(1, TestName = "SendFailure_1")]
        public async Task SendFailureDoesNotOwnAnUnreturnedResponse(int mode)
        {
            SetResponse(Payload);
            _handler.FailSend = true;
            var result = await Invoke(0, mode != 0);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Does.Contain("fixture send failure"));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Response.DisposeCalls, Is.Zero);
            Assert.That(((ObservedContent)_handler.Response.Content).DisposeCalls, Is.Zero);
        }

        private void SetResponse(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            _handler.Response = new ObservedResponse(status) { Content = new ObservedContent(body) };
        }

        private void AssertRequest(HttpMethod method, string path)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.Null);
            Assert.That(_handler.HasAuthorization, Is.False);
        }

        private void AssertOwned()
        {
            TestContext.WriteLine("Response/content dispose calls before fixture cleanup: " + _handler.Response.DisposeCalls + "/" + ((ObservedContent)_handler.Response.Content).DisposeCalls);
            Assert.That(_handler.Response.DisposeCalls, Is.EqualTo(1));
            Assert.That(((ObservedContent)_handler.Response.Content).DisposeCalls, Is.EqualTo(1));
        }

        private static async Task<Tuple<OrderCustomFieldCreateResponse, string>> Invoke(int verb, bool useAsync)
        {
            var manager = new Route4MeManager(string.Empty);
            var parameters = new OrderCustomFieldParameters
            {
                OrderCustomFieldId = 4102444800L,
                OrderCustomFieldName = "fixture-name",
                OrderCustomFieldLabel = "Fixture label",
                OrderCustomFieldType = "text"
            };
            if (useAsync)
            {
                if (verb == 0) return await manager.CreateOrderCustomUserFieldAsync(parameters);
                if (verb == 1) return await manager.UpdateOrderCustomUserFieldAsync(parameters);
                return await manager.RemoveOrderCustomUserFieldAsync(parameters);
            }
            OrderCustomFieldCreateResponse result;
            string error;
            if (verb == 0) result = manager.CreateOrderCustomUserField(parameters, out error);
            else if (verb == 1) result = manager.UpdateOrderCustomUserField(parameters, out error);
            else result = manager.RemoveOrderCustomUserField(parameters, out error);
            return Tuple.Create(result, error);
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            public ObservedResponse Response { get; set; }
            public bool FailSend { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasAuthorization { get; private set; }
            public HttpContent RequestContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasAuthorization = request.Headers.Authorization != null;
                RequestContent = request.Content;
                if (FailSend) throw new InvalidOperationException("fixture send failure");
                Response.RequestMessage = request;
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