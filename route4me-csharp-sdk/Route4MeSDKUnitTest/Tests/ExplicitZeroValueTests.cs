using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ExplicitZeroValueTests
    {
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClients.Clear();
                foreach (var origin in new[] { R4MEInfrastructureSettings.MainHost, new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority) })
                {
                    _previousClients.Add(origin, _cache[origin]);
                    _cache.Remove(origin);
                }
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var previous in _previousClients)
                {
                    var testClient = _cache[previous.Key];
                    _cache.Remove(previous.Key);
                    if (previous.Value != null) _cache.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public async Task BarcodeRequestPreservesSuppliedNumbers(bool useAsync, int state)
        {
            _handler.ResponseBody = "{\"status\":true}";
            var barcode = CreateBarcode(state);
            var parameters = new SaveAddressBarcodesParameters
            {
                RouteId = "fixture-route",
                RouteDestinationId = 123,
                Barcodes = new[] { barcode }
            };
            var manager = new AddressBarcodeManagerV5("unused");
            if (useAsync)
            {
                var response = await manager.SaveAddressBarcodesAsync(parameters);
                Assert.That(response.Item2, Is.Null);
                Assert.That(response.Item1.Status, Is.True);
            }
            else
            {
                var response = manager.SaveAddressBarcodes(parameters, out var error);
                Assert.That(error, Is.Null);
                Assert.That(response.Status, Is.True);
            }

            AssertPost(R4MEInfrastructureSettingsV5.AddressBarcodes);
            AssertDefaultSerialization(parameters, state);
            Assert.That((string)_handler.Body["route_id"], Is.EqualTo("fixture-route"));
            Assert.That((long)_handler.Body["route_destination_id"], Is.EqualTo(123));
            var sent = (JObject)_handler.Body["barcodes"][0];
            Assert.That((string)sent["barcode"], Is.EqualTo("fixture-barcode"));
            Assert.That((string)sent["scanned_at"], Is.EqualTo("2026-01-02T03:04:05+03:00"));
            AssertBarcodeNumbers(sent, state);
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public async Task DynamicInsertPreservesSuppliedPercentage(bool useAsync, int state)
        {
            _handler.ResponseBody = "[{\"route_id\":\"fixture-match\"}]";
            var parameters = CreateDynamicInsert(state);
            var manager = new RouteManagerV5("unused");
            DynamicInsertMatchedRoute[] response;
            if (useAsync)
            {
                var result = await manager.DynamicInsertRouteAddressesAsync(parameters);
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                response = manager.DynamicInsertRouteAddresses(parameters, out var error);
                Assert.That(error, Is.Null);
            }

            AssertPost(R4MEInfrastructureSettingsV5.RouteAddressDynamicInsert);
            AssertDefaultSerialization(parameters, state);
            AssertNumber(_handler.Body, "max_increase_percent_allowed", state, 500);
            Assert.That((string)_handler.Body["route_ids"][0], Is.EqualTo("fixture-route"));
            Assert.That((string)_handler.Body["query"], Is.EqualTo("2026-01-02T03:04:05+03:00"));
            Assert.That(response, Has.Length.EqualTo(1));
            Assert.That(response[0].RouteId, Is.EqualTo("fixture-match"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GenericBarcodeSerializersKeepExistingContract(bool useNewtonsoft)
        {
            foreach (var state in new[] { 0, 1, 2 })
            {
                var original = CreateBarcode(state);
                double latitude = original.Latitude;
                long timestamp = original.TimestampUtc;
                Assert.That(latitude, Is.EqualTo(state == 2 ? 12.5 : 0));
                Assert.That(timestamp, Is.EqualTo(state == 2 ? 456 : 0));
                var json = Serialize(original, useNewtonsoft);
                var serializedState = useNewtonsoft ? (state == 0 ? 1 : state) : (state == 1 ? 0 : state);
                AssertBarcodeNumbers(JObject.Parse(json), serializedState);
                var copy = Deserialize<BarcodeDataRequest>(json, useNewtonsoft);
                Assert.That(copy.Latitude, Is.EqualTo(latitude));
                Assert.That(copy.TimestampUtc, Is.EqualTo(timestamp));
                AssertBarcodeNumbers(JObject.Parse(Serialize(copy, useNewtonsoft)), serializedState);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GenericDynamicInsertSerializersKeepExistingContract(bool useNewtonsoft)
        {
            foreach (var state in new[] { 0, 1, 2 })
            {
                var original = CreateDynamicInsert(state);
                int percentage = original.MaxIncreasePercentAllowed;
                Assert.That(percentage, Is.EqualTo(state == 2 ? 500 : 0));
                var json = Serialize(original, useNewtonsoft);
                var serializedState = useNewtonsoft ? (state == 0 ? 1 : state) : (state == 1 ? 0 : state);
                AssertNumber(JObject.Parse(json), "max_increase_percent_allowed", serializedState, 500);
                var copy = Deserialize<DynamicInsertRequest>(json, useNewtonsoft);
                var baseline = Deserialize<LegacyDynamicInsertValue>(json, useNewtonsoft);
                // Default Json.NET reads skip 500 under the existing member metadata.
                var expectedPercentage = useNewtonsoft && state == 2 ? 0 : percentage;
                Assert.That(baseline.MaxIncreasePercentAllowed, Is.EqualTo(expectedPercentage));
                Assert.That(copy.MaxIncreasePercentAllowed, Is.EqualTo(baseline.MaxIncreasePercentAllowed));
                var roundTripState = useNewtonsoft && state == 2 ? 1 : serializedState;
                AssertNumber(JObject.Parse(Serialize(copy, useNewtonsoft)), "max_increase_percent_allowed", roundTripState, 500);
            }
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public async Task DynamicInsertDispatchPreservesSuppliedPercentage(bool useAsync, int state)
        {
            _handler.ResponseBody = "{\"job_id\":\"fixture-job\"}";
            var parameters = CreateDynamicInsert(state);
            var manager = new RouteManagerV5("unused");
            DynamicInsertJob response;
            if (useAsync)
            {
                var result = await manager.DispatchDynamicInsertRouteAddressesAsync(parameters);
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                response = manager.DispatchDynamicInsertRouteAddresses(parameters, out var error);
                Assert.That(error, Is.Null);
            }

            AssertPost(R4MEInfrastructureSettingsV5.RouteAddressDynamicInsertAsync);
            AssertDefaultSerialization(parameters, state);
            AssertNumber(_handler.Body, "max_increase_percent_allowed", state, 500);
            Assert.That((string)_handler.Body["route_ids"][0], Is.EqualTo("fixture-route"));
            Assert.That(response.JobId, Is.EqualTo("fixture-job"));
        }

        [TestCase(false, false, 0, TestName = "BarcodeSyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(false, true, 0, TestName = "BarcodeSyncZeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, false, 0, TestName = "BarcodeAsyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, true, 0, TestName = "BarcodeAsyncZeroSerializationFailureKeepsResultResponse")]
        [TestCase(false, false, 1, TestName = "DynamicInsertSyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(false, true, 1, TestName = "DynamicInsertSyncZeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, false, 1, TestName = "DynamicInsertAsyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, true, 1, TestName = "DynamicInsertAsyncZeroSerializationFailureKeepsResultResponse")]
        [TestCase(false, false, 2, TestName = "DynamicDispatchSyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(false, true, 2, TestName = "DynamicDispatchSyncZeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, false, 2, TestName = "DynamicDispatchAsyncNonzeroSerializationFailureKeepsResultResponse")]
        [TestCase(true, true, 2, TestName = "DynamicDispatchAsyncZeroSerializationFailureKeepsResultResponse")]
        public async Task SerializationFailureKeepsResultResponse(bool useAsync, bool explicitZero, int operation)
        {
            var endpoint = operation == 0 ? R4MEInfrastructureSettingsV5.AddressBarcodes :
                operation == 1 ? R4MEInfrastructureSettingsV5.RouteAddressDynamicInsert :
                R4MEInfrastructureSettingsV5.RouteAddressDynamicInsertAsync;
            GenericParameters parameters;
            if (operation == 0)
                parameters = new SaveAddressBarcodesParameters
                {
                    RouteId = "fixture-route",
                    Barcodes = new BarcodeDataRequest[]
                    {
                        new ThrowingBarcode { Latitude = explicitZero ? 0 : 12.5 }
                    }
                };
            else
                parameters = new DynamicInsertRequest
                {
                    RouteIds = new[] { "fixture-route" },
                    MaxIncreasePercentAllowed = explicitZero ? 0 : 500,
                    Filters = new ThrowingFilters()
                };

            var baseline = new BaselineManager();
            ResultResponse expected;
            object original;
            if (useAsync)
            {
                var response = await baseline.SendAsync(parameters, endpoint);
                original = response.Item1;
                expected = response.Item2;
            }
            else
                original = baseline.GetJsonObjectFromAPI<object>(parameters, endpoint, HttpMethodType.Post, out expected);
            Assert.That(original, Is.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(expected.Status, Is.False);
            Assert.That(expected.Messages, Does.ContainKey("Error"));
            Assert.That(string.Join(" ", expected.Messages.SelectMany(pair => pair.Value)),
                Does.Contain("fixture serialization failure"));

            ResultResponse error;
            object result;
            var routes = new RouteManagerV5("unused");
            if (operation == 0)
            {
                var barcodes = new AddressBarcodeManagerV5("unused");
                if (useAsync)
                {
                    var response = await barcodes.SaveAddressBarcodesAsync((SaveAddressBarcodesParameters)parameters);
                    result = response.Item1;
                    error = response.Item2;
                }
                else
                    result = barcodes.SaveAddressBarcodes((SaveAddressBarcodesParameters)parameters, out error);
            }
            else if (operation == 1)
            {
                if (useAsync)
                {
                    var response = await routes.DynamicInsertRouteAddressesAsync((DynamicInsertRequest)parameters);
                    result = response.Item1;
                    error = response.Item2;
                    Assert.That(response.Item3, Is.Null);
                }
                else
                    result = routes.DynamicInsertRouteAddresses((DynamicInsertRequest)parameters, out error);
            }
            else
            {
                if (useAsync)
                {
                    var response = await routes.DispatchDynamicInsertRouteAddressesAsync((DynamicInsertRequest)parameters);
                    result = response.Item1;
                    error = response.Item2;
                }
                else
                    result = routes.DispatchDynamicInsertRouteAddresses((DynamicInsertRequest)parameters, out error);
            }

            Assert.That(result, Is.Null);
            Assert.That(error, Is.Not.Null);
            Assert.That(error.Status, Is.EqualTo(expected.Status));
            Assert.That(error.Messages.Keys, Is.EquivalentTo(expected.Messages.Keys));
            foreach (var message in expected.Messages)
                Assert.That(error.Messages[message.Key], Is.EqualTo(message.Value), message.Key);
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void BarcodePublicMetadataAndReflectionRemainCompatible()
        {
            AssertPublicMember<BarcodeDataRequest>("Latitude", typeof(double), "lat");
            AssertPublicMember<BarcodeDataRequest>("Longitude", typeof(double), "lan");
            AssertPublicMember<BarcodeDataRequest>("TimestampDate", typeof(long), "timestamp_date");
            AssertPublicMember<BarcodeDataRequest>("TimestampUtc", typeof(long), "timestamp_utc");
            var changed = R4MeUtils.GetPropertiesWithDifferentValues(CreateBarcode(2), CreateBarcode(0), out var error);
            Assert.That(error, Is.Empty);
            Assert.That(changed, Does.Contain("Latitude"));
            Assert.That(changed, Does.Contain("Longitude"));
            Assert.That(changed, Does.Contain("TimestampDate"));
            Assert.That(changed, Does.Contain("TimestampUtc"));
        }

        [Test]
        public void DynamicInsertPublicMetadataAndReflectionRemainCompatible()
        {
            AssertPublicMember<DynamicInsertRequest>("MaxIncreasePercentAllowed", typeof(int), "max_increase_percent_allowed");
            var property = typeof(DynamicInsertRequest).GetProperty("MaxIncreasePercentAllowed");
            Assert.That(property.GetCustomAttribute<System.ComponentModel.DefaultValueAttribute>().Value, Is.EqualTo(500));
            var changed = R4MeUtils.GetPropertiesWithDifferentValues(CreateDynamicInsert(2), CreateDynamicInsert(0), out var error);
            Assert.That(error, Is.Empty);
            Assert.That(changed, Does.Contain("MaxIncreasePercentAllowed"));
        }

        private static void AssertPublicMember<T>(string name, Type type, string wireName)
        {
            var property = typeof(T).GetProperty(name);
            Assert.That(property.PropertyType, Is.EqualTo(type));
            var member = property.GetCustomAttribute<DataMemberAttribute>();
            Assert.That(member, Is.Not.Null);
            Assert.That(member.Name, Is.EqualTo(wireName));
            Assert.That(member.EmitDefaultValue, Is.False);
            Assert.That(property.GetCustomAttribute<IgnoreDataMemberAttribute>(), Is.Null);
        }

        private static BarcodeDataRequest CreateBarcode(int state)
        {
            var request = new BarcodeDataRequest { Barcode = "fixture-barcode", ScannedAt = "2026-01-02T03:04:05+03:00" };
            if (state != 0)
            {
                request.Latitude = state == 1 ? 0 : 12.5;
                request.Longitude = state == 1 ? 0 : -45.5;
                request.TimestampDate = state == 1 ? 0 : 123;
                request.TimestampUtc = state == 1 ? 0 : 456;
            }
            return request;
        }

        private static DynamicInsertRequest CreateDynamicInsert(int state)
        {
            var request = new DynamicInsertRequest { RouteIds = new[] { "fixture-route" }, Query = "2026-01-02T03:04:05+03:00" };
            if (state != 0) request.MaxIncreasePercentAllowed = state == 1 ? 0 : 500;
            return request;
        }

        private static void AssertBarcodeNumbers(JObject body, int state)
        {
            AssertNumber(body, "lat", state, 12.5);
            AssertNumber(body, "lan", state, -45.5);
            AssertNumber(body, "timestamp_date", state, 123);
            AssertNumber(body, "timestamp_utc", state, 456);
            Assert.That(body.Property("Latitude"), Is.Null);
            Assert.That(body.Property("Longitude"), Is.Null);
        }

        private static void AssertNumber(JObject body, string name, int state, double nonzero)
        {
            if (state == 0) Assert.That(body.Property(name), Is.Null, name);
            else
            {
                Assert.That(body.Property(name), Is.Not.Null, name);
                Assert.That((double)body[name], Is.EqualTo(state == 1 ? 0 : nonzero), name);
            }
        }

        private static string Serialize(object value, bool useNewtonsoft)
        {
            return useNewtonsoft ? R4MeUtils.SerializeObjectToJson(value, true) : R4MeUtils.SerializeObjectToJson(value);
        }

        private static T Deserialize<T>(string json, bool useNewtonsoft)
        {
            if (useNewtonsoft) return JsonConvert.DeserializeObject<T>(json);
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }

        private void AssertDefaultSerialization(GenericParameters parameters, int state)
        {
            if (state == 1) return;
            Assert.That(_handler.RawBody, Is.EqualTo(R4MeUtils.SerializeObjectToJson(parameters)));
            Assert.That(_handler.Charset, Is.Null);
        }

        private void AssertPost(string endpoint)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
        }

        [DataContract]
        private sealed class LegacyDynamicInsertValue : GenericParameters
        {
            [DataMember(Name = "max_increase_percent_allowed", EmitDefaultValue = false)]
            [System.ComponentModel.DefaultValue(500)]
            public int MaxIncreasePercentAllowed { get; set; }
        }

        [DataContract]
        private sealed class ThrowingBarcode : BarcodeDataRequest
        {
            [DataMember(Name = "fixture_failure")]
            public string Failure
            {
                get => throw new InvalidOperationException("fixture serialization failure");
                set { }
            }
        }

        [DataContract]
        private sealed class ThrowingFilters : RouteFilterParametersFilters
        {
            [DataMember(Name = "fixture_failure")]
            public string Failure
            {
                get => throw new InvalidOperationException("fixture serialization failure");
                set { }
            }
        }

        private sealed class BaselineManager : Route4MeManagerBase
        {
            public BaselineManager() : base("unused") { }

            public Task<Tuple<object, ResultResponse, string>> SendAsync(GenericParameters parameters, string endpoint)
            {
                return GetJsonObjectFromAPIAsync<object>(parameters, endpoint, HttpMethodType.Post, null, false, false);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string MediaType { get; private set; }
            public string Charset { get; private set; }
            public string RawBody { get; private set; }
            public JObject Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                MediaType = request.Content.Headers.ContentType.MediaType;
                Charset = request.Content.Headers.ContentType.CharSet;
                RawBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                using (var text = new StringReader(RawBody))
                using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None })
                    Body = JObject.Load(reader);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
            }
        }
    }
}