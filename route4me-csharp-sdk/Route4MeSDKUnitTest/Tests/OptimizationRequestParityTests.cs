using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OptimizationRequestParityTests
    {
        private const string OfflineKey = "unused-offline-key";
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
            _origin = new Uri(R4MEInfrastructureSettings.ApiHost).GetLeftPart(UriPartial.Authority);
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

        [TestCase(false)]
        [TestCase(true)]
        public async Task SyncAndAsyncSendIdenticalRequestsAndReturnTypedResponses(bool includeOptionalValues)
        {
            var manager = new OptimizationManagerV5(OfflineKey);
            var syncResponse = manager.RunOptimization(CreateParameters(includeOptionalValues), out var syncError);
            var asyncResult = await manager.RunOptimizationAsync(CreateParameters(includeOptionalValues));

            Assert.That(syncError, Is.Null);
            Assert.That(asyncResult.Item2, Is.Null);
            AssertTypedResponse(syncResponse);
            AssertTypedResponse(asyncResult.Item1);
            Assert.That(_handler.Requests.Count, Is.EqualTo(2));

            foreach (var request in _handler.Requests)
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(request.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.ApiHost));
                Assert.That(HttpUtility.ParseQueryString(request.Uri.Query)["api_key"], Is.EqualTo(OfflineKey));
                Assert.That(request.MediaType, Is.EqualTo("application/json"));
                Assert.That(request.Accept, Does.Contain("application/json"));
                Assert.That(request.Authorization, Is.Null);

                var body = JObject.Parse(request.Body);
                Assert.That((string)body["parameters"]["route_name"], Is.EqualTo("Offline route"));
                Assert.That(body["parameters"]["vehicle"], Is.Null);
                Assert.That(body["parameters"]["advanced_constraints"], Is.Null);
                Assert.That(body["addresses"].Count(), Is.EqualTo(2));
                Assert.That((string)body["addresses"][0]["address"], Is.EqualTo("Origin"));
                Assert.That((double)body["addresses"][0]["lat"], Is.EqualTo(0));
                Assert.That((double)body["addresses"][0]["lng"], Is.EqualTo(0));
                Assert.That((double)body["addresses"][1]["lat"], Is.EqualTo(1.25));
                Assert.That((double)body["addresses"][1]["lng"], Is.EqualTo(-2.5));
                if (includeOptionalValues)
                {
                    Assert.That((string)body["addresses"][1]["alias"], Is.EqualTo("Delivery"));
                    Assert.That((bool)body["addresses"][1]["is_depot"], Is.False);
                }
                else
                {
                    Assert.That(body["addresses"][1]["alias"], Is.Null);
                    Assert.That(body["addresses"][1]["is_depot"], Is.Null);
                }
            }

            Assert.That(_handler.Requests[0].Uri, Is.EqualTo(_handler.Requests[1].Uri));
            Assert.That(_handler.Requests[0].Body, Is.EqualTo(_handler.Requests[1].Body));
        }

        private static OptimizationParameters CreateParameters(bool includeOptionalValues)
        {
            return new OptimizationParameters
            {
                Parameters = new RouteParameters { RouteName = "Offline route", Vehicle = null, AdvancedConstraints = null },
                Addresses = new[]
                {
                    new Address { AddressString = "Origin", Latitude = 0, Longitude = 0, IsDepot = true },
                    new Address
                    {
                        AddressString = "Destination",
                        Latitude = 1.25,
                        Longitude = -2.5,
                        Alias = includeOptionalValues ? "Delivery" : null,
                        IsDepot = includeOptionalValues ? (bool?)false : null
                    }
                }
            };
        }

        private static void AssertTypedResponse(DataObject response)
        {
            Assert.That(response, Is.Not.Null);
            Assert.That(response.OptimizationProblemId, Is.EqualTo("offline-optimization"));
            Assert.That(response.Parameters.RouteName, Is.EqualTo("Returned route"));
            Assert.That(response.Addresses, Has.Length.EqualTo(1));
            Assert.That(response.Addresses[0].AddressString, Is.EqualTo("Returned stop"));
            Assert.That(response.Addresses[0].Latitude, Is.EqualTo(1.25));
            Assert.That(response.Addresses[0].Longitude, Is.EqualTo(-2.5));
        }

        private sealed class RequestSnapshot
        {
            public Uri Uri { get; set; }
            public HttpMethod Method { get; set; }
            public string Body { get; set; }
            public string MediaType { get; set; }
            public string[] Accept { get; set; }
            public string Authorization { get; set; }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public List<RequestSnapshot> Requests { get; } = new List<RequestSnapshot>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(new RequestSnapshot
                {
                    Uri = request.RequestUri,
                    Method = request.Method,
                    Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false),
                    MediaType = request.Content.Headers.ContentType?.MediaType,
                    Accept = request.Headers.Accept.Select(value => value.MediaType).ToArray(),
                    Authorization = request.Headers.Authorization?.ToString()
                });

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                        "{\"optimization_problem_id\":\"offline-optimization\",\"parameters\":{\"route_name\":\"Returned route\"},\"addresses\":[{\"address\":\"Returned stop\",\"lat\":1.25,\"lng\":-2.5}]}")))
                };
            }
        }
    }
}