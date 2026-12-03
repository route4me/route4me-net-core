using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GeocodingSaveJsonTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private GeocodingSaveResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new GeocodingSaveResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null) _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false, "ABC-123", true, TestName = "SyncSavesAlphanumericIdAsString")]
        [TestCase(true, "ABC-123", true, TestName = "AsyncSavesAlphanumericIdAsString")]
        [TestCase(false, "quote\" slash\\ newline\n café", true, TestName = "SyncEscapesIdCharacters")]
        [TestCase(true, "quote\" slash\\ newline\n café", true, TestName = "AsyncEscapesIdCharacters")]
        [TestCase(false, "00123", true, TestName = "SyncPreservesNumericLookingString")]
        [TestCase(true, "00123", true, TestName = "AsyncPreservesNumericLookingString")]
        [TestCase(false, "ABC-123", false, TestName = "SyncPreservesRejectedStatus")]
        [TestCase(true, "ABC-123", false, TestName = "AsyncPreservesRejectedStatus")]
        public async Task SaveUsesValidJsonString(bool asynchronous, string identifier, bool status)
        {
            _handler.ResponseBody = status ? "{\"status\":true}" : "{\"status\":false}";
            var manager = new Route4MeManager("unused");
            bool saved;
            if (asynchronous)
            {
                var response = await manager.SaveGeocodedAddressesToDatabaseAsync(identifier);
                Assert.That(response.Item2, Is.Empty);
                saved = response.Item1;
            }
            else
            {
                saved = manager.SaveGeocodedAddressesToDatabase(identifier, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(saved, Is.EqualTo(status));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.SaveGeocodedAddresses));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var body = JObject.Parse(_handler.RequestBody);
            Assert.That(body.Count, Is.EqualTo(1));
            Assert.That(body["optimization_problem_id"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)body["optimization_problem_id"], Is.EqualTo(identifier));
        }

        private sealed class GeocodingSaveResponseHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public string RequestBody { get; private set; }
            public string MediaType { get; private set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                MediaType = request.Content.Headers.ContentType.MediaType;
                RequestBody = await request.Content.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}