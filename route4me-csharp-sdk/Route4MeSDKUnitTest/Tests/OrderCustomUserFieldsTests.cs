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
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Orders;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderCustomUserFieldsTests
    {
        private string _previousApiKey;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _origin;
        private TextWriter _previousOutput;
        private StringWriter _output;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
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
            Console.SetOut(_previousOutput);
            _output.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ReadsTheTopLevelResourceAndTypedData(int mode)
        {
            _handler.ResponseBody = "{\"data\":[{\"order_custom_field_id\":4294967296,\"root_owner_member_id\":2147483648,\"order_custom_field_name\":\"synthetic name\",\"order_custom_field_label\":\"synthetic label\",\"order_custom_field_type\":\"text\",\"order_custom_field_type_info\":[\"alpha\",\"beta\\nline\",\"\u00e9\"]},{\"order_custom_field_id\":0,\"root_owner_member_id\":0,\"order_custom_field_type_info\":[]},{}]}";
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Data.Length, Is.EqualTo(3));
            var field = response.Item1.Data[0];
            Assert.That(field.OrderCustomFieldId, Is.EqualTo(4294967296L));
            Assert.That(field.RootOwnerMemberId, Is.EqualTo(2147483648L));
            Assert.That(field.OrderCustomFieldName, Is.EqualTo("synthetic name"));
            Assert.That(field.OrderCustomFieldLabel, Is.EqualTo("synthetic label"));
            Assert.That(field.OrderCustomFieldType, Is.EqualTo("text"));
            Assert.That(field.OrderCustomFieldTypeInfo, Is.EqualTo(new[] { "alpha", "beta\nline", "\u00e9" }));
            Assert.That(response.Item1.Data[1].OrderCustomFieldId, Is.Zero);
            Assert.That(response.Item1.Data[1].RootOwnerMemberId, Is.Zero);
            Assert.That(response.Item1.Data[1].OrderCustomFieldTypeInfo, Is.Empty);
            Assert.That(response.Item1.Data[2].OrderCustomFieldId, Is.Null);
            Assert.That(response.Item1.Data[2].RootOwnerMemberId, Is.Null);
            Assert.That(response.Item1.Data[2].OrderCustomFieldTypeInfo, Is.Null);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyDataRemainsAnEmptyArray(int mode)
        {
            _handler.ResponseBody = "{\"data\":[]}";
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Data, Is.Empty);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public async Task MissingDataIsNotReplacedWithAnEmptyArray(int mode, bool explicitNull)
        {
            _handler.ResponseBody = explicitNull ? "{\"data\":null}" : "{}";
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1, Is.Not.Null);
            Assert.That(response.Item1.Data, Is.Null);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task NullResponseKeepsTheBaseReaderConvention(int mode)
        {
            _handler.ResponseBody = "null";
            var response = await Invoke(mode);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Null);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public async Task HttpFailureReturnsAnErrorDespiteSuccessShapedContent(int mode, bool connectionContent)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ConnectionContent = connectionContent;
            _handler.ResponseBody = "{\"data\":[{\"order_custom_field_id\":123}]}";
            var response = await Invoke(mode);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public async Task MalformedContentReturnsTheSdkError(int mode, bool empty)
        {
            _handler.ResponseBody = empty ? string.Empty : "not JSON";
            var response = await Invoke(mode);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest("/modules/api/v5.0/order-custom-user-fields");
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExistingOrdersPlatformMethodRetainsItsUuidContract(bool asynchronous)
        {
            _handler.ResponseBody = "{\"data\":[{\"order_custom_field_uuid\":\"fixture-uuid\",\"order_custom_field_type_info\":{\"short_label\":\"fixture\"}}]}";
            var manager = new OrderManagerV5("unused");
            CustomUserFieldsResponse response;
            ResultResponse error;
            if (asynchronous)
            {
                var result = await manager.GetCustomUserFieldsAsync();
                response = result.Item1;
                error = result.Item2;
            }
            else response = manager.GetCustomUserFields(out error);
            Assert.That(error, Is.Null);
            Assert.That(response.Data[0].OrderCustomFieldUuid, Is.EqualTo("fixture-uuid"));
            Assert.That((string)response.Data[0].OrderCustomFieldTypeInfo["short_label"], Is.EqualTo("fixture"));
            AssertRequest("/modules/api/v5.0/orders-platform/order-custom-user-fields");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExampleRequiresCredentialsBeforeSending(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.ThrowsAsync<InvalidOperationException>(async () => { await Invoke(asynchronous ? 3 : 2); });
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private static async Task<Tuple<OrderCustomUserFieldsResponse, ResultResponse>> Invoke(int mode)
        {
            if (mode == 3) return await OrderCustomUserFieldsExample.ReadAsync();
            if (mode == 2)
            {
                var response = OrderCustomUserFieldsExample.Read(out var error);
                return Tuple.Create(response, error);
            }
            var manager = new OrderManagerV5("unused");
            if (mode == 1) return await manager.GetOrderCustomUserFieldsAsync();
            var fields = manager.GetOrderCustomUserFields(out var fieldsError);
            return Tuple.Create(fields, fieldsError);
        }

        private void AssertRequest(string path)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.RequestBody, Is.Null);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            Assert.That(query.AllKeys.Where(key => !string.IsNullOrEmpty(key)), Is.Empty);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{}";
            public bool ConnectionContent { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(ResponseBody);
                HttpContent content = ConnectionContent
                    ? new HttpConnectionResponseContent(bytes)
                    : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the platform-content path without a live connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}