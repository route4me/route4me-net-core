using System;
using System.Collections;
using System.Collections.Generic;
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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class VehicleTrackExampleTests
    {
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
            Assert.That(_output.ToString(), Does.Contain("fixture-vehicle:"));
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
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"data\":[{\"vehicle_id\":\"fixture-vehicle\",\"lat\":1.25,\"lng\":2.5,\"timestamp\":123}]}")))
                });
            }
        }
    }
}