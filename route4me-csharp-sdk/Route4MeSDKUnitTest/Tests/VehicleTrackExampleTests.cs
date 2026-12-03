using System;
using System.Collections;
using System.Collections.Generic;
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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using VehicleParameters = Route4MeSDK.QueryTypes.V5.VehicleParameters;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class VehicleTrackExampleTests
    {
        private const string MappedResponse = "{\"data\":[{\"vehicle_id\":\"fixture-vehicle\",\"member_id\":123,\"lat\":1.25,\"lng\":2.5,\"altitude\":30,\"speed\":40,\"timestamp\":4102444800}]}";
        private const string LegacyResponse = "{\"data\":[{\"VehicleId\":\"fixture-vehicle\",\"MemberId\":123,\"Latitude\":1.25,\"Longitude\":2.5,\"Altitude\":30,\"Speed\":40,\"Timestamp\":4102444800}]}";
        private static readonly string Origin = new Uri(R4MEInfrastructureSettingsV5.Vehicles).GetLeftPart(UriPartial.Authority);
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [Test]
        [SetCulture("en-US")]
        public void ExplicitCommandReadsOnlyTheVehicleTrack()
        {
            Assert.That(VehicleTrackExample.Run(new[] { "vehicle-track", "fixture-vehicle", "2026-01-01", "2026-01-02" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.Vehicles + "/fixture-vehicle/track"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["start"], Is.EqualTo("2026-01-01"));
            Assert.That(query["end"], Is.EqualTo("2026-01-02"));
            Assert.That(_output.ToString(), Does.Contain("Received 1 track points."));
            Assert.That(_output.ToString(), Does.Contain("fixture-vehicle: 1.25, 2.5 at 4102444800"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task BothReadersPreserveEveryTrackField(int scenario)
        {
            _handler.Body = scenario < 2 ? MappedResponse : LegacyResponse;
            var result = await ReadTrack(scenario % 2 == 1);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Data, Has.Length.EqualTo(1));
            var point = result.Item1.Data[0];
            Assert.That(point.VehicleId, Is.EqualTo("fixture-vehicle"));
            Assert.That(point.MemberId, Is.EqualTo(123L));
            Assert.That(point.Latitude, Is.EqualTo(1.25));
            Assert.That(point.Longitude, Is.EqualTo(2.5));
            Assert.That(point.Altitude, Is.EqualTo(30));
            Assert.That(point.Speed, Is.EqualTo(40));
            Assert.That(point.Timestamp, Is.EqualTo(4102444800L));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task LegacyFieldsKeepPrecedenceIncludingNull(int scenario)
        {
            _handler.Body = "{\"data\":[{\"VehicleId\":\"2026-01-01T00:00:00.000Z\",\"vehicle_id\":\"other\",\"lat\":1.25,\"Latitude\":null,\"timestamp\":4102444800,\"Timestamp\":0}]}";
            var result = await ReadTrack(scenario == 1);
            Assert.That(result.Item2, Is.Null);
            var point = result.Item1.Data[0];
            Assert.That(point.VehicleId, Is.EqualTo("2026-01-01T00:00:00.000Z"));
            Assert.That(point.Latitude, Is.Null);
            Assert.That(point.Timestamp, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task MalformedPayloadReturnsTheExistingErrorShape(int scenario)
        {
            _handler.Body = scenario < 2 ? "{\"data\":[{\"timestamp\":\"invalid-number\",\"Timestamp\":\"invalid-number\"}]}" : "{";
            var result = await ReadTrack(scenario % 2 == 1);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages["Error"], Has.Length.EqualTo(1));
            Assert.That(result.Item2.Messages["Error"][0], Is.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task HttpFailureReturnsTheExistingErrorShape(int scenario)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await ReadTrack(scenario == 1);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages["Error"][0], Does.Contain("400"));
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task InheritedStateMatchesTheOriginalReader(int scenario)
        {
            _handler.Body = "{\"ParametersCollection\":{\"ignored\":\"value\"},\"ConvertBooleansToInteger\":true,\"data\":[{\"VehicleId\":\"fixture-vehicle\",\"ParametersCollection\":{\"ignored\":\"value\"},\"ConvertBooleansToInteger\":false}]}";
            VehicleTrackResponse baseline;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Body)))
                baseline = stream.ReadObject<VehicleTrackResponse>();
            Assert.That(baseline.ParametersCollection, Is.Null);
            Assert.That(baseline.ConvertBooleansToInteger, Is.False);
            var result = await ReadTrack(scenario == 1);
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
        [TestCase(3)]
        public async Task TrailingMalformedInputReturnsAnError(int scenario)
        {
            _handler.Body = LegacyResponse + (scenario < 2 ? " unexpected" : " {}");
            var result = await ReadTrack(scenario % 2 == 1);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages["Error"][0], Is.Not.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MalformedMappedAliasesCannotReplaceLegacyValues(int scenario)
        {
            _handler.Body = "{\"data\":[{\"lat\":\"ignored-invalid-number\",\"Latitude\":null,\"Timestamp\":4102444800,\"timestamp\":{\"ignored\":true}}]}";
            var result = await ReadTrack(scenario == 1);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Data[0].Latitude, Is.Null);
            Assert.That(result.Item1.Data[0].Timestamp, Is.EqualTo(4102444800L));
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
            _handler.Body = payloads[scenario / 2];
            var result = await ReadTrack(scenario % 2 == 1);
            Assert.That(result.Item2, Is.Null);
            if (scenario < 2) Assert.That(result.Item1, Is.Null);
            else if (scenario < 6) Assert.That(result.Item1.Data, Is.Null);
            else if (scenario < 8) Assert.That(result.Item1.Data, Is.Empty);
            else Assert.That(result.Item1.Data, Is.EqualTo(new VehicleTrackItem[] { null }));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task EnvelopeBehaviorMatchesTheOriginalReader(int scenario)
        {
            var payloads = new[] { "true", "false", LegacyResponse.Replace("\"data\":", "\"Data\":"), LegacyResponse };
            _handler.Body = payloads[scenario / 2];
            VehicleTrackResponse baseline = null;
            Exception baselineError = null;
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(_handler.Body)))
                    baseline = stream.ReadObject<VehicleTrackResponse>();
            }
            catch (Exception error)
            {
                baselineError = error;
            }

            var result = await ReadTrack(scenario % 2 == 1);
            if (scenario < 4)
            {
                Assert.That(baselineError, Is.Not.Null);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
                Assert.That(result.Item2.Messages["Error"][0], Is.Not.Empty);
            }
            else
            {
                Assert.That(baselineError, Is.Null);
                Assert.That(result.Item2, Is.Null);
                Assert.That(R4MeUtils.SerializeObjectToJson(result.Item1), Is.EqualTo(R4MeUtils.SerializeObjectToJson(baseline)));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void StandaloneSerializationKeepsItsExistingFieldNames(int serializer)
        {
            var point = new VehicleTrackItem
            {
                VehicleId = "fixture-vehicle",
                MemberId = 123,
                Latitude = 1.25,
                Longitude = 2.5,
                Altitude = 30,
                Speed = 40,
                Timestamp = 4102444800L
            };
            var json = serializer == 0 ? R4MeUtils.SerializeObjectToJson(point) :
                serializer == 1 ? R4MeUtils.SerializeObjectToJson(point, false) : JsonConvert.SerializeObject(point);
            var actual = JObject.Parse(json);
            var expected = JObject.Parse(serializer == 0 ? LegacyResponse : MappedResponse)["data"][0];
            Assert.That(JToken.DeepEquals(actual, expected), Is.True, json);
        }

        [Test]
        public void PublicSerializationMetadataRemainsUnchanged()
        {
            Assert.That(typeof(VehicleTrackItem).GetCustomAttribute<DataContractAttribute>(false), Is.Null);
            var expected = new Dictionary<string, string>
            {
                { "VehicleId", "vehicle_id" }, { "MemberId", "member_id" },
                { "Latitude", "lat" }, { "Longitude", "lng" }, { "Altitude", "altitude" },
                { "Speed", "speed" }, { "Timestamp", "timestamp" }
            };
            foreach (var member in expected)
            {
                var attribute = typeof(VehicleTrackItem).GetProperty(member.Key).GetCustomAttribute<DataMemberAttribute>();
                Assert.That(attribute.Name, Is.EqualTo(member.Value));
                Assert.That(attribute.EmitDefaultValue, Is.False);
            }
            Assert.That(typeof(VehicleTrackItem).GetProperty("Timestamp").PropertyType, Is.EqualTo(typeof(long?)));
        }

        private Task<Tuple<VehicleTrackResponse, ResultResponse>> ReadTrack(bool asynchronous)
        {
            var manager = new VehicleManagerV5("unused");
            var parameters = new VehicleParameters { VehicleId = "fixture-vehicle", Start = "2026-01-01", End = "2026-01-02" };
            if (asynchronous) return manager.GetVehicleTrackAsync(parameters);
            var response = manager.GetVehicleTrack(parameters, out var error);
            return Task.FromResult(Tuple.Create(response, error));
        }

        [Test]
        public void HelpDoesNotSendARequest()
        {
            Assert.That(VehicleTrackExample.Run(new[] { "vehicle-track", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/vehicles/{vehicle-id}/track"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var variants = new[]
            {
                new[] { "vehicle-track" },
                new[] { "vehicle-track", "invalid/vehicle", "2026-01-01", "2026-01-02" },
                new[] { "vehicle-track", "fixture-vehicle", "invalid-date", "2026-01-02" },
                new[] { "vehicle-track", "fixture-vehicle", "2026-01-03", "2026-01-02" }
            };
            var args = variants[scenario];
            Assert.That(VehicleTrackExample.Run(args), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(VehicleTrackExample.Run(new[] { "vehicle-track", "fixture-vehicle", "2026-01-01", "2026-01-02" }), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void FailedRequestReturnsNonzeroWithoutPrintingCredentials()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(VehicleTrackExample.Run(new[] { "vehicle-track", "fixture-vehicle", "2026-01-01", "2026-01-02" }), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("api_key="));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = MappedResponse;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Body)))
                });
            }
        }
    }
}