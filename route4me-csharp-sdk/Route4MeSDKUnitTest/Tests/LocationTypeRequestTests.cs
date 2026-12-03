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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Locations;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Locations;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LocationTypeRequestTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private string _origin;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _origin = new Uri(R4MEInfrastructureSettingsV5.LocationTypes).GetLeftPart(UriPartial.Authority);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[_origin];
                _cachedClients.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[_origin];
                _cachedClients.Remove(_origin);
                if (_previousClient != null) _cachedClients.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [TestCase(false, "null")]
        [TestCase(true, "null")]
        [TestCase(false, "default")]
        [TestCase(true, "default")]
        [TestCase(false, "empty-filters")]
        [TestCase(true, "empty-filters")]
        [TestCase(false, "query")]
        [TestCase(true, "query")]
        [TestCase(false, "body")]
        [TestCase(true, "body")]
        [TestCase(false, "query-and-body")]
        [TestCase(true, "query-and-body")]
        public async Task LocationTypesPreserveQueryAndSendOnlySuppliedBodyFields(bool useAsync, string scenario)
        {
            var request = scenario == "null" ? null : new GetLocationTypesRequest();
            var hasBody = scenario == "body" || scenario == "query-and-body";
            var hasQuery = scenario == "query" || scenario == "query-and-body";
            if (scenario == "empty-filters") request.Filters = new LocationTypeFilters();
            if (hasQuery) request.ParametersCollection.Add("caller_value", "A & B");
            if (hasBody)
            {
                request.Page = 2;
                request.PerPage = 25;
                request.Filters = new LocationTypeFilters
                {
                    IsParentType = true,
                    IsChildType = false,
                    OnlyCustomTypes = false,
                    SearchQuery = "Depot & Caf\u00e9"
                };
            }

            var manager = new LocationManagerV5("unused-offline-key");
            LocationTypeCollection response;
            if (useAsync)
            {
                var result = await manager.GetLocationTypesAsync(request);
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                response = manager.GetLocationTypes(request, out var error);
                Assert.That(error, Is.Null);
            }

            AssertResponse(response);
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.LocationTypes));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused-offline-key"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            Assert.That(query["caller_value"], Is.EqualTo(hasQuery ? "A & B" : null));
            Assert.That(query["filters"], Is.Null);
            Assert.That(query["page"], Is.Null);
            Assert.That(query["per_page"], Is.Null);
            if (hasQuery) Assert.That(request.ParametersCollection["caller_value"], Is.EqualTo("A & B"));

            if (hasBody)
            {
                Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
                Assert.That(_handler.CharSet, Is.EqualTo("utf-8"));
                var body = JObject.Parse(_handler.Body);
                Assert.That((int)body["page"], Is.EqualTo(2));
                Assert.That((int)body["per_page"], Is.EqualTo(25));
                Assert.That((bool)body["filters"]["is_parent_type"], Is.True);
                Assert.That((bool)body["filters"]["is_child_type"], Is.False);
                Assert.That((bool)body["filters"]["only_custom_types"], Is.False);
                Assert.That((string)body["filters"]["search_query"], Is.EqualTo("Depot & Caf\u00e9"));
                Assert.That(body["caller_value"], Is.Null);
            }
            else
            {
                Assert.That(_handler.Body, Is.Null);
                Assert.That(_handler.MediaType, Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExistingProtectedGetContentRemainsIgnored(bool useAsync)
        {
            var manager = new ExistingGetCaller();
            using (var content = new StringContent("historically ignored"))
            {
                LocationTypeCollection response;
                if (useAsync)
                {
                    var result = await manager.GetWithContentAsync(content);
                    Assert.That(result.Item2, Is.Null);
                    response = result.Item1;
                }
                else
                {
                    response = manager.GetWithContent(content, out var error);
                    Assert.That(error, Is.Null);
                }

                AssertResponse(response);
                Assert.That(_handler.Count, Is.EqualTo(1));
                Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(_handler.Body, Is.Null);
            }
        }

        private static void AssertResponse(LocationTypeCollection response)
        {
            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data, Has.Length.EqualTo(1));
            Assert.That(response.Data[0].LocationTypeId, Is.EqualTo("offline-type"));
            Assert.That(response.Data[0].Name, Is.EqualTo("Depot"));
            Assert.That(response.Meta.CurrentPage, Is.EqualTo(2));
            Assert.That(response.Meta.PerPage, Is.EqualTo(25));
        }

        private sealed class ExistingGetCaller : Route4MeManagerBase
        {
            public ExistingGetCaller() : base("unused-offline-key")
            {
            }

            public LocationTypeCollection GetWithContent(HttpContent content, out ResultResponse error)
            {
                return GetJsonObjectFromAPI<LocationTypeCollection>(new GenericParameters(),
                    R4MEInfrastructureSettingsV5.LocationTypes, HttpMethodType.Get, content, false, false, out error);
            }

            public Task<Tuple<LocationTypeCollection, ResultResponse, string>> GetWithContentAsync(HttpContent content)
            {
                return GetJsonObjectFromAPIAsync<LocationTypeCollection>(new GenericParameters(),
                    R4MEInfrastructureSettingsV5.LocationTypes, HttpMethodType.Get, content, false, false);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public string Body { get; private set; }
            public string MediaType { get; private set; }
            public string CharSet { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                if (request.Content != null)
                {
                    Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                    MediaType = request.Content.Headers.ContentType?.MediaType;
                    CharSet = request.Content.Headers.ContentType?.CharSet;
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                        "{\"data\":[{\"location_type_id\":\"offline-type\",\"name\":\"Depot\"}],\"meta\":{\"current_page\":2,\"per_page\":25}}")))
                };
            }
        }
    }
}