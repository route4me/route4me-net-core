using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class VehicleLocationsExampleTests
    {
        private const string MappedResponse = "{\"data\":[{\"vehicle_id\":\"fixture-vehicle\",\"lat\":1.25,\"lng\":2.5,\"activity_timestamp\":4102444800}]}";
        private const string LegacyResponse = "{\"data\":[{\"VehicleId\":\"fixture-vehicle\",\"Latitude\":1.25,\"Longitude\":2.5,\"ActivityTimestamp\":4102444800}]}";
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private CultureInfo _previousCulture;
        private StringWriter _output;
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
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            _origin = new Uri(R4MEInfrastructureSettingsV5.VehicleLocation).GetLeftPart(UriPartial.Authority);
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
            Console.SetError(_previousError);
            CultureInfo.CurrentCulture = _previousCulture;
            _output.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MultipleIdsUseArrayQueryAndTypedOutput(bool useAsync)
        {
            var ids = new[] { "vehicle A&1", "vehicle/B+2,#" };
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, ids)), Is.Zero);
            AssertReadOnlyRequest();
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.GetValues("ids[]"), Is.EqualTo(ids));
            Assert.That(Array.FindAll(query.AllKeys, key => !string.IsNullOrEmpty(key)), Is.EqualTo(new[] { "ids[]" }));
            Assert.That(_output.ToString(), Does.Contain("Received 2 vehicle locations."));
            Assert.That(_output.ToString(), Does.Contain("vehicle-one: latitude=12.5, longitude=-42.25, activity_timestamp=1700000000"));
            Assert.That(_output.ToString(), Does.Contain("vehicle-two: latitude=-1.25, longitude=2.5, activity_timestamp=1700000001"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SingleIdUsesArrayOverload(bool useAsync)
        {
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, "one-vehicle")), Is.Zero);
            AssertReadOnlyRequest();
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).GetValues("ids[]"), Is.EqualTo(new[] { "one-vehicle" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingCoordinatesDifferFromZero(bool useAsync)
        {
            _handler.Json = "{\"data\":[{\"vehicle_id\":\"zero\",\"lat\":0,\"lng\":0,\"activity_timestamp\":0},{\"vehicle_id\":\"missing\"}]}";
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, "zero", "missing")), Is.Zero);
            AssertReadOnlyRequest();
            Assert.That(_output.ToString(), Does.Contain("zero: latitude=0, longitude=0, activity_timestamp=0"));
            Assert.That(_output.ToString(), Does.Contain("missing: latitude=unknown, longitude=unknown, activity_timestamp=unknown"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyLocationsAreSuccessful(bool useAsync)
        {
            _handler.Json = "{\"data\":[]}";
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, "vehicle")), Is.Zero);
            AssertReadOnlyRequest();
            Assert.That(_output.ToString(), Does.Contain("Received 0 vehicle locations."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingDataReturnsFailure(bool useAsync)
        {
            _handler.Json = "{}";
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, "vehicle")), Is.EqualTo(1));
            AssertReadOnlyRequest();
            Assert.That(_output.ToString(), Does.Contain("Unable to read vehicle locations."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedRequestDoesNotPrintDiagnostics(bool useAsync)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "{\"status\":false,\"messages\":{\"Error\":[\"diagnostic unused\"]}}";
            Assert.That(VehicleLocationsExample.Run(Arguments(useAsync, "vehicle")), Is.EqualTo(1));
            AssertReadOnlyRequest();
            Assert.That(_output.ToString(), Does.Contain("Unable to read vehicle locations."));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("diagnostic"));
        }

        [Test]
        public void HelpDoesNotRequireCredentialsOrSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(VehicleLocationsExample.Run(new[] { "vehicle-locations", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/modules/api/v5.0/vehicles/location"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var cases = new[]
            {
                new[] { "vehicle-locations" },
                new[] { "vehicle-locations", " " },
                new[] { "vehicle-locations", "--async" },
                new[] { "vehicle-locations", "--help", "--async" },
                new[] { "vehicle-locations", "vehicle", "--async", "vehicle-two" },
                new[] { "vehicle-locations", "vehicle", "--help" }
            };
            Assert.That(VehicleLocationsExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(VehicleLocationsExample.Run(Arguments(false, "vehicle")), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private void AssertReadOnlyRequest()
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.VehicleLocation));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.Null);
            Assert.That(_handler.HasContent, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task SdkOverloadsReadBothFormats(int scenario)
        {
            _handler.Json = scenario < 4 ? MappedResponse : LegacyResponse;
            var result = await ReadLocations(scenario % 4);
            Assert.That(result.Item2, Is.Null);
            var location = result.Item1.Data[0];
            Assert.That(location.VehicleId, Is.EqualTo("fixture-vehicle"));
            Assert.That(location.Latitude, Is.EqualTo(1.25));
            Assert.That(location.Longitude, Is.EqualTo(2.5));
            Assert.That(location.ActivityTimestamp, Is.EqualTo(4102444800L));
            AssertReadOnlyRequest();
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).GetValues("ids[]"), Is.EqualTo(new[] { "fixture-vehicle" }));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task LegacyValuesKeepNullAndZeroPrecedence(int overload)
        {
            _handler.Json = "{\"data\":[{\"VehicleId\":\"2026-01-01T00:00:00.000Z\",\"vehicle_id\":\"other\",\"Latitude\":null,\"lat\":1.25,\"Longitude\":0,\"lng\":{\"ignored\":true},\"ActivityTimestamp\":0,\"activity_timestamp\":\"ignored-invalid-number\"}]}";
            var result = await ReadLocations(overload);
            Assert.That(result.Item2, Is.Null);
            var location = result.Item1.Data[0];
            Assert.That(location.VehicleId, Is.EqualTo("2026-01-01T00:00:00.000Z"));
            Assert.That(location.Latitude, Is.Null);
            Assert.That(location.Longitude, Is.Zero);
            Assert.That(location.ActivityTimestamp, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task FacadeArrayOverloadsReadMappedFields(bool useAsync)
        {
            _handler.Json = MappedResponse;
            var manager = new Route4MeManagerV5("unused");
            VehicleLocationResponse response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.GetVehicleLocationsAsync(new[] { "fixture-vehicle" });
                response = result.Item1;
                error = result.Item2;
                Assert.That(result.Item3, Is.Null);
            }
            else response = manager.GetVehicleLocations(new[] { "fixture-vehicle" }, out error);
            Assert.That(error, Is.Null);
            Assert.That(response.Data[0].VehicleId, Is.EqualTo("fixture-vehicle"));
            Assert.That(response.Data[0].ActivityTimestamp, Is.EqualTo(4102444800L));
            AssertReadOnlyRequest();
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
        public async Task EmptyAndNullResponsesKeepTheirShape(int scenario)
        {
            var payloads = new[] { "null", "{}", "{\"data\":null}", "{\"data\":[]}", "{\"data\":[null]}" };
            _handler.Json = payloads[scenario / 2];
            var result = await ReadLocations(scenario % 2);
            Assert.That(result.Item2, Is.Null);
            if (scenario < 2) Assert.That(result.Item1, Is.Null);
            else if (scenario < 6) Assert.That(result.Item1.Data, Is.Null);
            else if (scenario < 8) Assert.That(result.Item1.Data, Is.Empty);
            else Assert.That(result.Item1.Data, Is.EqualTo(new VehicleLocationItem[] { null }));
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
        public async Task InvalidResponsesKeepTheErrorConvention(int scenario)
        {
            var payloads = new[]
            {
                "{", "{\"data\":{}}", "{\"data\":[{\"lat\":\"invalid-number\"}]}",
                LegacyResponse + " {}", "{\"data\":[],\"data\":[]}", "[]"
            };
            _handler.Json = payloads[scenario / 2];
            var result = await ReadLocations(scenario % 2);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages["Error"], Has.Length.EqualTo(1));
            Assert.That(result.Item2.Messages["Error"][0], Is.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EnvelopeCasingAndUnknownFieldsMatchTheOriginalReader(int scenario)
        {
            _handler.Json = scenario < 2
                ? LegacyResponse.Replace("\"data\":", "\"Data\":")
                : LegacyResponse.Replace("{\"data\":", "{\"ignored\":{\"nested\":[1,2]},\"data\":");
            VehicleLocationResponse baseline;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Json)))
                baseline = stream.ReadObject<VehicleLocationResponse>();
            var result = await ReadLocations(scenario % 2);
            Assert.That(result.Item2, Is.Null);
            Assert.That(R4MeUtils.SerializeObjectToJson(result.Item1), Is.EqualTo(R4MeUtils.SerializeObjectToJson(baseline)));
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task InheritedStateMatchesTheOriginalReader(int overload)
        {
            _handler.Json = "{\"ParametersCollection\":{\"ignored\":\"value\"},\"ConvertBooleansToInteger\":true,\"data\":[{\"VehicleId\":\"fixture-vehicle\",\"ParametersCollection\":{\"ignored\":\"value\"},\"ConvertBooleansToInteger\":false}]}";
            VehicleLocationResponse baseline;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Json)))
                baseline = stream.ReadObject<VehicleLocationResponse>();
            var result = await ReadLocations(overload);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.ParametersCollection, Is.EqualTo(baseline.ParametersCollection));
            Assert.That(result.Item1.ConvertBooleansToInteger, Is.EqualTo(baseline.ConvertBooleansToInteger));
            if (baseline.Data[0].ParametersCollection == null)
                Assert.That(result.Item1.Data[0].ParametersCollection, Is.Null);
            else
                Assert.That(result.Item1.Data[0].ParametersCollection, Is.EquivalentTo(baseline.Data[0].ParametersCollection));
            Assert.That(result.Item1.Data[0].ConvertBooleansToInteger, Is.EqualTo(baseline.Data[0].ConvertBooleansToInteger));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void StandaloneSerializationKeepsItsExistingFieldNames(int serializer)
        {
            var location = new VehicleLocationItem
            {
                VehicleId = "fixture-vehicle",
                Latitude = 1.25,
                Longitude = 2.5,
                ActivityTimestamp = 4102444800L
            };
            var json = serializer == 0 ? R4MeUtils.SerializeObjectToJson(location) :
                serializer == 1 ? R4MeUtils.SerializeObjectToJson(location, false) : JsonConvert.SerializeObject(location);
            var expected = JObject.Parse(serializer == 0 ? LegacyResponse : MappedResponse)["data"][0];
            Assert.That(JToken.DeepEquals(JObject.Parse(json), expected), Is.True, json);
        }

        [Test]
        public void PublicSerializationMetadataRemainsUnchanged()
        {
            Assert.That(typeof(VehicleLocationItem).GetCustomAttribute<DataContractAttribute>(false), Is.Null);
            var expected = new Dictionary<string, string>
            {
                { "VehicleId", "vehicle_id" }, { "Latitude", "lat" },
                { "Longitude", "lng" }, { "ActivityTimestamp", "activity_timestamp" }
            };
            foreach (var member in expected)
            {
                var attribute = typeof(VehicleLocationItem).GetProperty(member.Key).GetCustomAttribute<DataMemberAttribute>();
                Assert.That(attribute.Name, Is.EqualTo(member.Value));
                Assert.That(attribute.EmitDefaultValue, Is.False);
            }
            Assert.That(typeof(VehicleLocationItem).GetProperty("Latitude").PropertyType, Is.EqualTo(typeof(double?)));
            Assert.That(typeof(VehicleLocationItem).GetProperty("Longitude").PropertyType, Is.EqualTo(typeof(double?)));
            Assert.That(typeof(VehicleLocationItem).GetProperty("ActivityTimestamp").PropertyType, Is.EqualTo(typeof(long?)));
        }

        private async Task<Tuple<VehicleLocationResponse, ResultResponse>> ReadLocations(int overload)
        {
            var manager = new VehicleManagerV5("unused");
            if (overload == 0)
            {
                var response = manager.GetVehicleLocations(new[] { "fixture-vehicle" }, out var error);
                return Tuple.Create(response, error);
            }
            if (overload == 1)
            {
                var result = await manager.GetVehicleLocationsAsync(new[] { "fixture-vehicle" });
                Assert.That(result.Item3, Is.Null);
                return Tuple.Create(result.Item1, result.Item2);
            }
            var parameters = new VehicleParameters();
            parameters.ParametersCollection.Add("ids[]", "fixture-vehicle");
            if (overload == 2)
            {
                var response = manager.GetVehicleLocations(parameters, out var error);
                return Tuple.Create(response, error);
            }
            return await manager.GetVehicleLocationsAsync(parameters);
        }

        private static string[] Arguments(bool useAsync, params string[] vehicleIds)
        {
            var args = new string[vehicleIds.Length + (useAsync ? 2 : 1)];
            args[0] = "vehicle-locations";
            Array.Copy(vehicleIds, 0, args, 1, vehicleIds.Length);
            if (useAsync) args[args.Length - 1] = "--async";
            return args;
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Json { get; set; } = "{\"data\":[{\"vehicle_id\":\"vehicle-one\",\"lat\":12.5,\"lng\":-42.25,\"activity_timestamp\":1700000000},{\"vehicle_id\":\"vehicle-two\",\"lat\":-1.25,\"lng\":2.5,\"activity_timestamp\":1700000001}]}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}