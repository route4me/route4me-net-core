using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyAsyncWriteStatusTests
    {
        // Baseline characterizes the current async guard before changing SDK code.
        private static readonly bool AcceptsAllSuccessfulStatuses = false;
        private const string Payload = "{\"result\":\"OK\",\"affected\":1,\"data\":{\"order_custom_field_id\":4102444800,\"order_custom_field_name\":\"fixture-name\",\"order_custom_field_label\":\"Montréal 東京\"}}";
        private static readonly string[] MissingBodies = { "", "null", "{" };
        private static readonly string[] FailedBodies = { "{\"errors\":[\"invalid fixture\",\"second diagnostic\"]}", Payload, "not JSON", "" };
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.MainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        public static IEnumerable<TestCaseData> SuccessCases()
        {
            for (int verb = 0; verb < 3; verb++)
                foreach (int status in new[] { 200, 201, 202, 303 })
                    for (int content = 0; content < 3; content++)
                        yield return new TestCaseData(verb, status, content).SetName($"AsyncWrite_{verb}_{status}_{content}");
        }

        public static IEnumerable<TestCaseData> MissingCases()
        {
            for (int verb = 0; verb < 3; verb++)
                foreach (int status in new[] { 200, 201, 204, 303 })
                    for (int body = 0; body < MissingBodies.Length; body++)
                        yield return new TestCaseData(verb, status, body).SetName($"Missing_{verb}_{status}_{body}");
        }

        public static IEnumerable<TestCaseData> FailureCases()
        {
            for (int verb = 0; verb < 3; verb++)
                for (int body = 0; body < FailedBodies.Length; body++)
                    yield return new TestCaseData(verb, body).SetName($"Rejected_{verb}_{body}");
        }

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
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
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }
            _handler.Dispose();
        }

        [TestCaseSource(nameof(SuccessCases))]
        public async Task PublicAsyncWritesPreserveSuccessfulBodies(int verb, int status, int content)
        {
            _handler.Status = status;
            _handler.ContentKind = content;
            var result = await Invoke(verb, true);
            TestContext.WriteLine($"Async write {verb}, status {status}, content {content}: hasResult={result.Item1 != null}.");
            if (ExpectedAsyncSuccess(status))
            {
                AssertResult(result.Item1);
                Assert.That(result.Item2, Is.Empty);
            }
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Does.StartWith("Response: ").And.Contain(Payload));
            }
            AssertCustomFieldRequests(verb, 1);

            // #271 already handles all 2xx synchronous writes; 303 remains an async-only legacy exception.
            var control = await Invoke(verb, false);
            if (status == 303)
            {
                Assert.That(control.Item1, Is.Null);
                Assert.That(control.Item2, Is.Not.Empty);
            }
            else
            {
                AssertResult(control.Item1);
                Assert.That(control.Item2, Is.Empty);
                if (ExpectedAsyncSuccess(status))
                    Assert.That(JsonConvert.SerializeObject(result.Item1), Is.EqualTo(JsonConvert.SerializeObject(control.Item1)));
            }
            AssertCustomFieldRequests(verb, 2);
        }

        [TestCaseSource(nameof(MissingCases))]
        public async Task MissingOrMalformedBodiesDoNotCreateSuccessfulObjects(int verb, int status, int body)
        {
            _handler.Status = status;
            _handler.Body = MissingBodies[body];
            var result = await Invoke(verb, true);
            Assert.That(result.Item1, Is.Null);
            if (body == 1 && ExpectedAsyncSuccess(status))
                Assert.That(result.Item2, Is.Empty, "A JSON null remains a null result, not an invented success object.");
            else
                Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            AssertCustomFieldRequests(verb, 1);
        }

        [TestCaseSource(nameof(FailureCases))]
        public async Task FailedHttpResponsesKeepTheirDiagnostics(int verb, int body)
        {
            _handler.Status = 400;
            _handler.Body = FailedBodies[body];
            var result = await Invoke(verb, true);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            if (body == 0) Assert.That(result.Item2, Is.EqualTo("invalid fixture; second diagnostic"));
            else if (body == 1) Assert.That(result.Item2, Is.EqualTo("Response: " + Payload));
            else Assert.That(result.Item2, Does.Contain("Fixture response"));
            AssertCustomFieldRequests(verb, 1);
        }

        [TestCase(299, TestName = "Boundary_299")]
        [TestCase(300, TestName = "Boundary_300")]
        public async Task UsesHttpSuccessBoundaryWithoutBroadeningOtherRedirects(int status)
        {
            _handler.Status = status;
            var result = await Invoke(0, true);
            if (ExpectedAsyncSuccess(status))
            {
                AssertResult(result.Item1);
                Assert.That(result.Item2, Is.Empty);
            }
            else
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.EqualTo("Response: " + Payload));
            }
            AssertCustomFieldRequests(0, 1);
        }

        [TestCase(403, TestName = "FailureStatus_403")]
        [TestCase(503, TestName = "FailureStatus_503")]
        public async Task OtherRejectedStatusesDoNotReturnBusinessObjects(int status)
        {
            _handler.Status = status;
            var result = await Invoke(0, true);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.EqualTo("Response: " + Payload));
            AssertCustomFieldRequests(0, 1);
        }

        [TestCase(0, 201, TestName = "Parser_0_201")]
        [TestCase(0, 202, TestName = "Parser_0_202")]
        [TestCase(0, 204, TestName = "Parser_0_204")]
        [TestCase(1, 201, TestName = "Parser_1_201")]
        [TestCase(1, 202, TestName = "Parser_1_202")]
        [TestCase(1, 204, TestName = "Parser_1_204")]
        public async Task OtherPublicParserModesKeepTheirResponseSemantics(int parser, int status)
        {
            _handler.Status = status;
            _handler.Body = status == 204 ? "" : parser == 0 ? "{\"optimization_problem_id\":\"fixture-optimization\"}" : "raw fixture Ω";
            var manager = new Route4MeManager(string.Empty);
            object value;
            string error;
            if (parser == 0)
            {
                var response = await manager.RunOptimizationAsync(new OptimizationParameters());
                value = response.Item1;
                error = response.Item2;
            }
            else
            {
                var response = await manager.BatchGeocodingAsync(new GeocodingParameters { ExportFormat = "json", Addresses = "fixture address" });
                value = response.Item1;
                error = response.Item2;
            }
            if (ExpectedAsyncSuccess(status))
            {
                Assert.That(error, Is.Empty);
                if (parser == 1) Assert.That(value, Is.EqualTo(_handler.Body));
                else if (status == 204) Assert.That(value, Is.Null);
                else Assert.That(((DataObject)value).OptimizationProblemId, Is.EqualTo("fixture-optimization"));
            }
            else
            {
                Assert.That(value, Is.Null);
                Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
            var request = _handler.Requests.Single();
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(request.Uri.AbsolutePath, Is.EqualTo(parser == 0 ? "/api.v4/optimization_problem.php" : "/api/geocoder.php"));
            AssertNoCredentials(request);
        }

        private static bool ExpectedAsyncSuccess(int status)
        {
            return status == 200 || status == 303 || AcceptsAllSuccessfulStatuses && status >= 200 && status < 300;
        }

        private static void AssertResult(OrderCustomFieldCreateResponse result)
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Result, Is.EqualTo("OK"));
            Assert.That(result.Affected, Is.EqualTo(1));
            Assert.That(result.Data, Is.Not.Null);
            Assert.That(result.Data.OrderCustomFieldId, Is.EqualTo(4102444800L));
            Assert.That(result.Data.OrderCustomFieldName, Is.EqualTo("fixture-name"));
            Assert.That(result.Data.OrderCustomFieldLabel, Is.EqualTo("Montréal 東京"));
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

        private void AssertCustomFieldRequests(int verb, int count)
        {
            Assert.That(_handler.Requests.Count, Is.EqualTo(count));
            foreach (var request in _handler.Requests)
            {
                Assert.That(request.Method, Is.EqualTo(verb == 0 ? HttpMethod.Post : verb == 1 ? HttpMethod.Put : HttpMethod.Delete));
                Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/api.v4/order_custom_user_fields.php"));
                AssertNoCredentials(request);
                var body = JObject.Parse(request.Body);
                Assert.That((long)body["order_custom_field_id"], Is.EqualTo(4102444800L));
                Assert.That((string)body["order_custom_field_name"], Is.EqualTo("fixture-name"));
                Assert.That((string)body["order_custom_field_label"], Is.EqualTo("Fixture label"));
            }
        }

        private static void AssertNoCredentials(RequestRecord request)
        {
            Assert.That(HttpUtility.ParseQueryString(request.Uri.Query)["api_key"], Is.Null);
            Assert.That(request.HasAuthorization, Is.False);
        }

        private sealed class RequestRecord
        {
            public HttpMethod Method { get; set; }
            public Uri Uri { get; set; }
            public string Body { get; set; }
            public bool HasAuthorization { get; set; }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public int Status { get; set; } = 200;
            public string Body { get; set; } = Payload;
            public int ContentKind { get; set; }
            public List<RequestRecord> Requests { get; } = new List<RequestRecord>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(new RequestRecord
                {
                    Method = request.Method,
                    Uri = request.RequestUri,
                    Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false),
                    HasAuthorization = request.Headers.Authorization != null
                });
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = ContentKind == 0 ? new StringContent(Body, Encoding.UTF8, "application/json")
                    : ContentKind == 1 ? (HttpContent)new ByteArrayContent(bytes) : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage((HttpStatusCode)Status)
                {
                    Content = content,
                    ReasonPhrase = "Fixture response",
                    RequestMessage = request
                };
            }
        }
    }
}