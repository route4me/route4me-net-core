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
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteTimezoneOptionTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private RouteResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            // Public route methods use a fixed origin. Preserve its cached client while
            // this fixture substitutes an in-memory handler for every request.
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new RouteResponseHandler();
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
                if (_previousClient != null)
                    _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [TestCase(false, TestName = "FalseFlagStaysOffWire")]
        [TestCase(true, TestName = "TrueFlagStaysOffWire")]
        public void FlagStaysOffWire(bool shift)
        {
            var parameters = new RouteParametersQuery { RouteId = "fixture-route", ShiftByTimeZone = shift };
            var query = HttpUtility.ParseQueryString(parameters.Serialize("unused"));

            Assert.That(query["route_id"], Is.EqualTo("fixture-route"));
            Assert.That(query["ShiftByTimeZone"], Is.Null);
            Assert.That(query["shift_by_timezone"], Is.Null);
            foreach (var json in new[]
            {
                R4MeUtils.SerializeObjectToJson(parameters),
                R4MeUtils.SerializeObjectToJson(parameters, true)
            })
            {
                var body = JObject.Parse(json);
                Assert.That(body.Property("ShiftByTimeZone"), Is.Null);
                Assert.That(body.Property("shift_by_timezone"), Is.Null);
            }
        }

        [Test]
        public Task SyncGetRouteLeavesTimesUnshifted()
        {
            return AssertRouteTimes(false, false);
        }

        [Test]
        public Task AsyncGetRouteLeavesTimesUnshifted()
        {
            return AssertRouteTimes(true, false);
        }

        [Test]
        public Task SyncGetRouteAppliesLocalOffsetWhenRequested()
        {
            return AssertRouteTimes(false, true);
        }

        [Test]
        public Task AsyncGetRouteAppliesLocalOffsetWhenRequested()
        {
            return AssertRouteTimes(true, true);
        }

        private async Task AssertRouteTimes(bool asynchronous, bool shift)
        {
            var offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            var expectedTime = DateTimeOffset.FromUnixTimeSeconds(172800 + 82800);
            if (shift) expectedTime = expectedTime.Add(offset);
            var expectedDate = new DateTimeOffset(expectedTime.UtcDateTime.Date, TimeSpan.Zero).ToUnixTimeSeconds();

            var parameters = new RouteParametersQuery { RouteId = "fixture-route", ShiftByTimeZone = shift };
            var manager = new Route4MeManager("unused");
            DataObjectRoute route;
            if (asynchronous)
            {
                var response = await manager.GetRouteAsync(parameters);
                Assert.That(response.Item2, Is.Empty);
                route = response.Item1;
            }
            else
            {
                route = manager.GetRoute(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.RouteHost));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["route_id"], Is.EqualTo("fixture-route"));
            Assert.That(query["ShiftByTimeZone"], Is.Null);
            Assert.That(query["shift_by_timezone"], Is.Null);
            Assert.That(_handler.HasRequestContent, Is.False);
            Assert.That(route, Is.Not.Null);
            Assert.That(route.Parameters.RouteDate, Is.EqualTo(expectedDate));
            Assert.That(route.Parameters.RouteTime, Is.EqualTo((int)expectedTime.TimeOfDay.TotalSeconds));
        }

        private sealed class RouteResponseHandler : HttpMessageHandler
        {
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasRequestContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasRequestContent = request.Content != null;
                const string responseBody = "{\"route_id\":\"fixture-route\",\"parameters\":{\"route_date\":172800,\"route_time\":82800}}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(responseBody))),
                    RequestMessage = request
                });
            }
        }
    }
}