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
using Route4MeSDKLibrary.DataTypes.V5.AddressBookContact;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AddressBookReadExamplesTests
    {
        private const string Query = "fixture + &/\"\u00e9";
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

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task ReadsUseTheExistingGetContract(int operation, bool asynchronous)
        {
            _handler.ResponseBody = SuccessBody(operation);
            var result = await Invoke(operation, asynchronous);
            Assert.That(result.Item2, Is.Null);
            if (operation == 0)
            {
                var page = (AddressBookContactsResponse)result.Item1;
                Assert.That(page.Total, Is.EqualTo(12));
                Assert.That(page.Fields, Is.EqualTo(new[] { "address_id", "address_alias" }));
                Assert.That(page.Results.Length, Is.EqualTo(1));
                Assert.That(page.Results[0].AddressId, Is.EqualTo(123));
                Assert.That(page.Results[0].AddressAlias, Is.EqualTo("synthetic alias"));
            }
            else if (operation == 1)
            {
                var clusters = (AddressBookContactsClusteringResponse)result.Item1;
                Assert.That(clusters.Total, Is.EqualTo(12));
                Assert.That(clusters.Clusters.Length, Is.EqualTo(1));
                Assert.That(clusters.Clusters[0].AddressCount, Is.EqualTo(12));
                Assert.That(clusters.Clusters[0].Cluster.Lat, Is.Zero);
                Assert.That(clusters.Clusters[0].Cluster.Lng, Is.EqualTo(-1.25));
                Assert.That(clusters.Clusters[0].Cluster.GeoHash, Is.EqualTo("fixture"));
                Assert.That(clusters.Clusters[0].Cluster.BoundaryBox[0], Is.EqualTo(new[] { 0.0, -1.25 }));
            }
            else
            {
                var fields = (CustomFieldsResponse)result.Item1;
                Assert.That(fields.CustomFields.Length, Is.EqualTo(1));
                Assert.That(fields.CustomFields[0].Label, Is.EqualTo("synthetic label"));
                Assert.That(fields.CustomFields[0].Value, Is.EqualTo("synthetic value"));
                Assert.That(fields.CustomFields[0].Kind, Is.EqualTo("static"));
                Assert.That(fields.CustomFields[0].Type, Is.EqualTo("text"));
                Assert.That(fields.CustomFields[0].OperatorsExclude, Is.EqualTo(new[] { "contains" }));
            }
            AssertRequest(operation, Query);
            Assert.That(_output.ToString(), Is.Empty, "The example must not print contact data or custom-field values.");
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task EmptyCollectionsRemainEmpty(int operation, bool asynchronous)
        {
            _handler.ResponseBody = operation == 0 ? "{\"results\":[],\"total\":0}"
                : operation == 1 ? "{\"clusters\":[],\"total\":0}" : "{\"custom_fields\":[]}";
            var result = await Invoke(operation, asynchronous);
            Assert.That(result.Item2, Is.Null);
            if (operation == 0)
            {
                Assert.That(((AddressBookContactsResponse)result.Item1).Results, Is.Empty);
                Assert.That(((AddressBookContactsResponse)result.Item1).Total, Is.Zero);
            }
            else if (operation == 1)
            {
                Assert.That(((AddressBookContactsClusteringResponse)result.Item1).Clusters, Is.Empty);
                Assert.That(((AddressBookContactsClusteringResponse)result.Item1).Total, Is.Zero);
            }
            else Assert.That(((CustomFieldsResponse)result.Item1).CustomFields, Is.Empty);
            AssertRequest(operation, Query);
        }

        [TestCase(0, false, false)]
        [TestCase(0, true, false)]
        [TestCase(1, false, false)]
        [TestCase(1, true, false)]
        [TestCase(2, false, false)]
        [TestCase(2, true, false)]
        [TestCase(0, false, true)]
        [TestCase(0, true, true)]
        [TestCase(1, false, true)]
        [TestCase(1, true, true)]
        [TestCase(2, false, true)]
        [TestCase(2, true, true)]
        public async Task HttpErrorsAreNotSuccessfulReads(int operation, bool asynchronous, bool connectionContent)
        {
            _handler.ResponseBody = SuccessBody(operation);
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ConnectionContent = connectionContent;
            var result = await Invoke(operation, asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task MalformedJsonKeepsTheSdkError(int operation, bool asynchronous)
        {
            _handler.ResponseBody = "not JSON";
            var result = await Invoke(operation, asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task NullResponsesRemainNull(int operation, bool asynchronous)
        {
            _handler.ResponseBody = "null";
            var result = await Invoke(operation, asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Null);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        public async Task OmittedSearchDoesNotAddAQueryFilter(int operation, bool asynchronous)
        {
            _handler.ResponseBody = SuccessBody(operation);
            var result = await Invoke(operation, asynchronous, null);
            Assert.That(result.Item2, Is.Null);
            AssertRequest(operation, null);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        public async Task AllDisplayIsPassedUnchanged(int operation, bool asynchronous)
        {
            _handler.ResponseBody = SuccessBody(operation);
            if (operation == 0)
            {
                if (asynchronous) Assert.That((await AddressBookReadExamples.ReadPageAsync(1, 10, "all", null)).Item2, Is.Null);
                else
                {
                    AddressBookReadExamples.ReadPage(1, 10, "all", null, out var error);
                    Assert.That(error, Is.Null);
                }
            }
            else
            {
                if (asynchronous) Assert.That((await AddressBookReadExamples.ReadClustersAsync("all", null)).Item2, Is.Null);
                else
                {
                    AddressBookReadExamples.ReadClusters("all", null, out var error);
                    Assert.That(error, Is.Null);
                }
            }
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["display"], Is.EqualTo("all"));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void MissingCredentialsDoNotSendARequest(int operation, bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.ThrowsAsync<InvalidOperationException>(async () => { await Invoke(operation, asynchronous); });
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public void InvalidInputsDoNotSendARequest(int scenario, bool asynchronous)
        {
            Assert.That(async () =>
            {
                if (scenario == 3)
                {
                    if (asynchronous) await AddressBookReadExamples.ReadClustersAsync("unrouted ", null);
                    else AddressBookReadExamples.ReadClusters("unrouted ", null, out _);
                }
                else
                {
                    uint page = scenario == 0 ? 0u : 1u;
                    uint perPage = scenario == 1 ? 0u : 10u;
                    string display = scenario == 2 ? "unknown" : "all";
                    if (asynchronous) await AddressBookReadExamples.ReadPageAsync(page, perPage, display, null);
                    else AddressBookReadExamples.ReadPage(page, perPage, display, null, out _);
                }
            }, Throws.InstanceOf<ArgumentException>());
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private static string SuccessBody(int operation)
        {
            if (operation == 0) return "{\"fields\":[\"address_id\",\"address_alias\"],\"results\":[{\"address_id\":123,\"address_alias\":\"synthetic alias\"}],\"total\":12}";
            if (operation == 1) return "{\"clusters\":[{\"cluster\":{\"geohash\":\"fixture\",\"lat\":0,\"lng\":-1.25,\"bbox\":[[0,-1.25],[1,0]]},\"address_count\":12}],\"total\":12}";
            return "{\"custom_fields\":[{\"label\":\"synthetic label\",\"value\":\"synthetic value\",\"kind\":\"static\",\"type\":\"text\",\"operators_exclude\":[\"contains\"]}]}";
        }

        private static async Task<Tuple<object, ResultResponse>> Invoke(int operation, bool asynchronous, string query = Query)
        {
            if (operation == 0)
            {
                if (asynchronous)
                {
                    var response = await AddressBookReadExamples.ReadPageAsync(2, 7, "routed", query);
                    return Tuple.Create((object)response.Item1, response.Item2);
                }
                var result = AddressBookReadExamples.ReadPage(2, 7, "routed", query, out var error);
                return Tuple.Create((object)result, error);
            }
            if (operation == 1)
            {
                if (asynchronous)
                {
                    var response = await AddressBookReadExamples.ReadClustersAsync("unrouted", query);
                    return Tuple.Create((object)response.Item1, response.Item2);
                }
                var result = AddressBookReadExamples.ReadClusters("unrouted", query, out var error);
                return Tuple.Create((object)result, error);
            }
            if (asynchronous)
            {
                var response = await AddressBookReadExamples.ReadCustomFieldsAsync();
                return Tuple.Create((object)response.Item1, response.Item2);
            }
            var fields = AddressBookReadExamples.ReadCustomFields(out var fieldsError);
            return Tuple.Create((object)fields, fieldsError);
        }

        private void AssertRequest(int operation, string query)
        {
            string path = operation == 0 ? "/addresses/index/pagination"
                : operation == 1 ? "/addresses/index/clustering" : "/addresses/custom-fields";
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/address-book" + path));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.RequestBody, Is.Null);
            var parameters = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(parameters["api_key"], Is.Null);
            if (operation == 0)
            {
                Assert.That(parameters["page"], Is.EqualTo("2"));
                Assert.That(parameters["per_page"], Is.EqualTo("7"));
            }
            if (operation != 2)
            {
                Assert.That(parameters["display"], Is.EqualTo(operation == 0 ? "routed" : "unrouted"));
                Assert.That(parameters["query"], Is.EqualTo(query));
            }
            int expectedCount = operation == 2 ? 0 : (operation == 0 ? 3 : 1) + (query == null ? 0 : 1);
            Assert.That(parameters.AllKeys.Count(key => !string.IsNullOrEmpty(key)), Is.EqualTo(expectedCount));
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

        // Uses the SDK's platform-content branch without a live connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}