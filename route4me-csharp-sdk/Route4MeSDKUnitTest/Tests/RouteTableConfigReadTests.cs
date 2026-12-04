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
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteTableConfigReadTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RoutesDatatableConfig).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private ConfigHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new ConfigHandler();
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

        private const string WireBody = "{\"api_capabilities\":{\"sortable_fields\":[\"route_name\",\"2026-12-01\"],\"sortable_fields_combinations\":[[\"route_name\",\"distance\"]],\"filterable_fields\":[],\"multi_sorting_enabled\":false,\"search\":true},\"api_preferences\":{\"force_server_side_search\":true,\"partial_load\":false,\"simple_pagination\":null}}";
        private const string LegacyBody = "{\"ApiCapabilities\":{\"SortableFields\":[\"route_name\",\"2026-12-01\"],\"SortableFieldsCombinations\":[[\"route_name\",\"distance\"]],\"FilterableFields\":[],\"MultiSortingEnabled\":false,\"Search\":true},\"ApiPreferences\":{\"ForceServerSideSearch\":true,\"PartialLoad\":false,\"SimplePagination\":null}}";

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, false)]
        [TestCase(false, false, true)]
        [TestCase(true, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        public async Task ReadsConfigurationFields(bool fallback, bool asynchronous, bool legacy)
        {
            _handler.Json = legacy ? LegacyBody : WireBody;
            var result = await Read(fallback, asynchronous);
            Assert.That(result.Item2, Is.Null);
            var capabilities = result.Item1.ApiCapabilities;
            var preferences = result.Item1.ApiPreferences;
            Assert.That(capabilities, Is.Not.Null);
            Assert.That(preferences, Is.Not.Null);
            Assert.That(capabilities.SortableFields, Is.EqualTo(new[] { "route_name", "2026-12-01" }));
            Assert.That(capabilities.SortableFieldsCombinations[0], Is.EqualTo(new[] { "route_name", "distance" }));
            Assert.That(capabilities.FilterableFields, Is.Empty);
            Assert.That(capabilities.MultiSortingEnabled, Is.False);
            Assert.That(capabilities.Search, Is.True);
            Assert.That(preferences.ForceServerSideSearch, Is.True);
            Assert.That(preferences.PartialLoad, Is.False);
            Assert.That(preferences.SimplePagination, Is.Null);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            string path = fallback ? "/routes/fallback/datatable/config" : "/routes/datatable/config";
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0" + path));
        }

        [TestCase("{}")]
        [TestCase("{\"unknown_property\":true}")]
        [TestCase("{\"api_capabilities\":null,\"api_preferences\":null}")]
        public async Task MissingSectionsStayNull(string json)
        {
            _handler.Json = json;
            var result = await Read(false, true);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ApiCapabilities, Is.Null);
            Assert.That(result.Item1.ApiPreferences, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ErrorStatusDoesNotReturnSuccessShapedBody(bool asynchronous)
        {
            _handler.StatusCode = HttpStatusCode.BadRequest;
            _handler.Json = WireBody;
            var result = await Read(true, asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task KeepsLegacyFieldWhenBothNamesArePresent(bool reverse)
        {
            string old = "\"ApiPreferences\":{\"PartialLoad\":false}";
            string wire = "\"api_preferences\":{\"partial_load\":true}";
            _handler.Json = "{" + (reverse ? wire + "," + old : old + "," + wire) + "}";
            var result = await Read(false, true);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ApiPreferences.PartialLoad, Is.False);
        }

        [Test]
        public async Task ReadsMixedNamesAndExplicitLegacyNulls()
        {
            _handler.Json = "{\"api_capabilities\":{\"Search\":null,\"search\":true,\"sortable_fields\":[\"route\"]},\"ApiPreferences\":{\"partial_load\":false}}";
            var result = await Read(true, false);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ApiCapabilities.Search, Is.Null);
            Assert.That(result.Item1.ApiCapabilities.SortableFields, Is.EqualTo(new[] { "route" }));
            Assert.That(result.Item1.ApiPreferences.PartialLoad, Is.False);
        }

        [TestCase("{")]
        [TestCase("{\"ApiCapabilities\":{\"Search\":\"not a boolean\"}}")]
        [TestCase("{\"api_capabilities\":{\"search\":\"not a boolean\"}}")]
        public async Task InvalidConfigurationReturnsAnError(string json)
        {
            _handler.Json = json;
            var result = await Read(false, true);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        [TestCase("null")]
        [TestCase("")]
        [TestCase("[]")]
        [TestCase("true")]
        [TestCase("{} {}")]
        [TestCase("{\"ApiCapabilities\":null,\"ApiPreferences\":{}}")]
        public async Task RetainsExistingDecoderBehaviorAtResponseBoundaries(string json)
        {
            RouteDataTableConfigResponse previous = null;
            bool failed = false;
            try
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
                previous = stream.ReadObject<RouteDataTableConfigResponse>();
            }
            catch (Exception)
            {
                failed = true;
            }

            _handler.Json = json;
            var result = await Read(false, true);
            Assert.That(result.Item2 != null, Is.EqualTo(failed));
            Assert.That(result.Item1 == null, Is.EqualTo(previous == null));
            if (previous != null)
            {
                Assert.That(result.Item1.ApiCapabilities == null, Is.EqualTo(previous.ApiCapabilities == null));
                Assert.That(result.Item1.ApiPreferences == null, Is.EqualTo(previous.ApiPreferences == null));
            }
        }

        [Test]
        public async Task IgnoresUnrelatedSectionsBesideConfiguration()
        {
            var unused = new string('x', 16384);
            _handler.Json = "{\"extensions\":{\"ApiPreferences\":{\"PartialLoad\":true},\"text\":\"" + unused
                + "\"},\"api_preferences\":{\"partial_load\":false}}";
            var result = await Read(false, true);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ApiPreferences.PartialLoad, Is.False);
        }

        private Task<Tuple<RouteDataTableConfigResponse, ResultResponse>> Read(bool fallback, bool asynchronous)
        {
            if (asynchronous)
            {
                var sdk = new Route4MeManagerV5("fixture");
                return fallback ? sdk.GetRouteDataTableFallbackConfigAsync() : sdk.GetRouteDataTableConfigAsync();
            }
            var manager = new RouteManagerV5("fixture");
            ResultResponse error;
            var result = fallback ? manager.GetRouteDataTableFallbackConfig(out error) : manager.GetRouteDataTableConfig(out error);
            return Task.FromResult(Tuple.Create(result, error));
        }

        private sealed class ConfigHandler : HttpMessageHandler
        {
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;
            public string Json { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(StatusCode)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}