using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class VehicleLocationsExampleTests
    {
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
            Assert.That(query.Count, Is.EqualTo(1));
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