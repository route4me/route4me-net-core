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

using Newtonsoft.Json;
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
    public class ActivityFeedCoverageTests
    {
        private const string OfflineKey = "unused-offline-key";
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClients.Clear();
                foreach (var origin in new[] { R4MEInfrastructureSettings.MainHost, "https://oa.route4me.com" })
                {
                    _previousClients.Add(origin, _cachedClients[origin]);
                    _cachedClients.Remove(origin);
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
                    var testClient = _cachedClients[previous.Key];
                    _cachedClients.Remove(previous.Key);
                    if (previous.Value != null) _cachedClients.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }

                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExistingCustomActivityMethodLogsTheSuppliedMessage(bool useAsync)
        {
            _handler.ResponseBody = "{\"status\":true}";
            var activity = new Activity
            {
                ActivityType = "user_message",
                ActivityMessage = "Depot check & ready",
                RouteId = "offline-route"
            };
            var manager = new Route4MeManager(OfflineKey);
            bool response;
            if (useAsync)
            {
                var result = await manager.LogCustomActivityAsync(activity);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.LogCustomActivity(activity, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(response, Is.True);
            AssertRequest(HttpMethod.Post, R4MEInfrastructureSettings.ActivityFeedHost);
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            var body = JObject.Parse(_handler.Body);
            Assert.That((string)body["activity_message"], Is.EqualTo(activity.ActivityMessage));
            Assert.That((string)body["activity_type"], Is.EqualTo(activity.ActivityType));
            Assert.That((string)body["route_id"], Is.EqualTo(activity.RouteId));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task ExistingActivityFeedSupportsTypeAndOptionalRouteFilters(bool useAsync, bool includeRoute)
        {
            _handler.ResponseBody = "{\"results\":[{\"activity_id\":\"offline-activity\",\"activity_type\":\"route-optimized\",\"activity_message\":\"Completed\"}],\"total\":1}";
            var parameters = new ActivityParameters
            {
                ActivityType = "route-optimized",
                RouteId = includeRoute ? "offline-route" : null,
                Limit = 10,
                Offset = 0
            };
            var manager = new Route4MeManager(OfflineKey);
            Activity[] response;
            if (useAsync)
            {
                var result = await manager.GetActivityFeedAsync(parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.GetActivityFeed(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            AssertRequest(HttpMethod.Get, R4MEInfrastructureSettings.ActivityFeedHost);
            Assert.That(_handler.Body, Is.Null);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["activity_type"], Is.EqualTo("route-optimized"));
            Assert.That(query["route_id"], Is.EqualTo(includeRoute ? "offline-route" : null));
            Assert.That(query["limit"], Is.EqualTo("10"));
            Assert.That(query["offset"], Is.EqualTo("0"));
            Assert.That(response, Has.Length.EqualTo(1));
            Assert.That(response[0].ActivityId, Is.EqualTo("offline-activity"));
            Assert.That(response[0].ActivityMessage, Is.EqualTo("Completed"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ActivityEventRetrievalPreservesEventMetadataAndUnknownFields(bool useAsync)
        {
            const string eventId = "0123456789abcdef0123456789abcdef";
            _handler.ResponseBody = "{\"data\":{\"event_id\":\"" + eventId + "\",\"activity_feed_id\":\"entry-id\",\"activity_type\":\"route.created\",\"activity_message\":\"Created route\",\"activity_timestamp\":1529327824,\"hidden\":false,\"route_id\":\"offline-route\",\"future_event\":{\"count\":3}},\"metadata\":{\"current_lang\":null,\"type_list\":[\"route.created\",\"member.created\"],\"future_metadata\":[true,5]},\"future_response\":\"preserved\"}";
            var manager = new Route4MeManager(OfflineKey);
            ActivityFeedEventResponse response;
            if (useAsync)
            {
                var result = await manager.GetActivityFeedEventAsync(eventId);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.GetActivityFeedEvent(eventId, out var error);
                Assert.That(error, Is.Empty);
            }

            AssertRequest(HttpMethod.Get, "https://oa.route4me.com/api/v1/feed/event/" + eventId);
            Assert.That(_handler.Body, Is.Null);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["hide"], Is.Null);
            Assert.That(response.Data.EventId, Is.EqualTo(eventId));
            Assert.That(response.Data.ActivityFeedId, Is.EqualTo("entry-id"));
            Assert.That(response.Data.ActivityType, Is.EqualTo("route.created"));
            Assert.That(response.Data.ActivityMessage, Is.EqualTo("Created route"));
            Assert.That(response.Data.ActivityTimestamp, Is.EqualTo(1529327824));
            Assert.That(response.Data.Hidden, Is.False);
            Assert.That(response.Data.RouteId, Is.EqualTo("offline-route"));
            Assert.That(response.Metadata.CurrentLanguage, Is.Null);
            Assert.That(response.Metadata.TypeList, Is.EqualTo(new[] { "route.created", "member.created" }));
            Assert.That((int)response.Data.AdditionalFields["future_event"]["count"], Is.EqualTo(3));
            Assert.That(JToken.DeepEquals(response.Metadata.AdditionalFields["future_metadata"], JArray.Parse("[true,5]")), Is.True);
            Assert.That((string)response.AdditionalFields["future_response"], Is.EqualTo("preserved"));
            var roundTrip = JObject.Parse(JsonConvert.SerializeObject(response));
            Assert.That(JToken.DeepEquals(roundTrip["data"]["future_event"], response.Data.AdditionalFields["future_event"]), Is.True);
            Assert.That(JToken.DeepEquals(roundTrip["metadata"]["future_metadata"], response.Metadata.AdditionalFields["future_metadata"]), Is.True);
            Assert.That((string)roundTrip["future_response"], Is.EqualTo("preserved"));
        }

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(false, "")]
        [TestCase(true, "")]
        [TestCase(false, " ")]
        [TestCase(true, " ")]
        public async Task ActivityEventRejectsMissingIdsWithoutSending(bool useAsync, string eventId)
        {
            var manager = new Route4MeManager(OfflineKey);
            ActivityFeedEventResponse response;
            string error;
            if (useAsync)
            {
                var result = await manager.GetActivityFeedEventAsync(eventId);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.GetActivityFeedEvent(eventId, out error);
            }

            Assert.That(response, Is.Null);
            Assert.That(error, Does.Contain("event ID"));
            Assert.That(_handler.Count, Is.Zero);
        }

        private void AssertRequest(HttpMethod method, string endpoint)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.EqualTo(OfflineKey));
            Assert.That(_handler.Authorization, Is.Null);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public string Body { get; private set; }
            public string MediaType { get; private set; }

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
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
            }
        }
    }
}