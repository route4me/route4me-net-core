using System;
using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Activities;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Activities;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ActivityFeedV5Tests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.ActivityFeed).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private FeedHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new FeedHandler();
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
                var client = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsEveryDocumentedField(bool asynchronous)
        {
            _handler.Body = "{\"total\":9007199254740993,\"results\":[{\"activity_id\":\"entry\",\"member_id\":0," +
                "\"activity_timestamp\":123.125,\"activity_type\":\"example\",\"activity_message\":\"text\"," +
                "\"route_id\":\"route\",\"route_destination_id\":18446744073709551615,\"note_id\":\"0007\"," +
                "\"member\":{\"member_id\":18446744073709551614.0,\"member_first_name\":\"A\",\"member_last_name\":\"B\"," +
                "\"member_email\":\"fixture@example.invalid\"}},null]}";
            var result = await Request(asynchronous, null);
            Assert.That(result.Item2, Is.Null);
            var page = result.Item1;
            Assert.That(page.Total, Is.EqualTo(9007199254740993L));
            Assert.That(page.Results.Length, Is.EqualTo(2));
            Assert.That(page.Results[1], Is.Null);
            var entry = page.Results[0];
            Assert.That(entry.ActivityId, Is.EqualTo("entry"));
            Assert.That(entry.MemberId, Is.Zero);
            Assert.That(entry.ActivityTimestamp, Is.EqualTo(123.125m));
            Assert.That(entry.ActivityType, Is.EqualTo("example"));
            Assert.That(entry.ActivityMessage, Is.EqualTo("text"));
            Assert.That(entry.RouteId, Is.EqualTo("route"));
            Assert.That(entry.RouteDestinationId, Is.EqualTo(18446744073709551615m));
            Assert.That(entry.NoteId, Is.EqualTo("0007"));
            Assert.That(entry.Member.MemberId, Is.EqualTo(18446744073709551614m));
            Assert.That(entry.Member.FirstName, Is.EqualTo("A"));
            Assert.That(entry.Member.LastName, Is.EqualTo("B"));
            Assert.That(entry.Member.Email, Is.EqualTo("fixture@example.invalid"));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task AppliesAllFiltersInAnyCulture(bool asynchronous, bool team)
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var query = new ActivityFeedQuery
                {
                    Query = "a+b & ü?",
                    RouteId = "route/#",
                    ActivityType = "example",
                    MemberId = 0,
                    Team = team,
                    Start = 123.5m,
                    End = 456.75m,
                    Limit = 20,
                    Offset = 4294967296m
                };
                var result = await Request(asynchronous, query);
                Assert.That(result.Item2, Is.Null);
                var fields = HttpUtility.ParseQueryString(_handler.Uri.Query.TrimStart('?', '&'));
                Assert.That(fields.Count, Is.EqualTo(9));
                Assert.That(fields["query"], Is.EqualTo(query.Query));
                Assert.That(fields["route_id"], Is.EqualTo(query.RouteId));
                Assert.That(fields["activity_type"], Is.EqualTo(query.ActivityType));
                Assert.That(fields["member_id"], Is.EqualTo("0"));
                Assert.That(fields["team"], Is.EqualTo(team ? "true" : "false"));
                Assert.That(fields["start"], Is.EqualTo("123.5"));
                Assert.That(fields["end"], Is.EqualTo("456.75"));
                Assert.That(fields["limit"], Is.EqualTo("20"));
                Assert.That(fields["offset"], Is.EqualTo("4294967296"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public async Task OmittedFiltersLeaveDefaultsToTheService(bool asynchronous, bool nullQuery)
        {
            var result = await Request(asynchronous, nullQuery ? null : new ActivityFeedQuery());
            Assert.That(result.Item2, Is.Null);
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(result.Item1.Total, Is.Zero);
            Assert.That(result.Item1.Results, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptySearchIsDistinctFromOmitted(bool asynchronous)
        {
            await Request(asynchronous, new ActivityFeedQuery { Query = "" });
            var fields = HttpUtility.ParseQueryString(_handler.Uri.Query.TrimStart('?', '&'));
            Assert.That(fields.AllKeys, Is.EqualTo(new[] { "query" }));
            Assert.That(fields["query"], Is.Empty);
        }

        [TestCase(false, "{}")]
        [TestCase(true, "{}")]
        [TestCase(false, "{\"results\":null,\"total\":null}")]
        [TestCase(true, "{\"results\":null,\"total\":null}")]
        public async Task MissingPageFieldsRemainUnknown(bool asynchronous, string json)
        {
            _handler.Body = json;
            var result = await Request(asynchronous, null);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Results, Is.Null);
            Assert.That(result.Item1.Total, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingItemFieldsAreDistinctFromExplicitZero(bool asynchronous)
        {
            _handler.Body = "{\"results\":[{}, {\"member\":{},\"activity_timestamp\":0,\"route_destination_id\":0}]}";
            var result = await Request(asynchronous, null);
            Assert.That(result.Item2, Is.Null);
            var first = result.Item1.Results[0];
            Assert.That(first.MemberId, Is.Null);
            Assert.That(first.Member, Is.Null);
            Assert.That(first.ActivityTimestamp, Is.Null);
            Assert.That(first.RouteDestinationId, Is.Null);
            var second = result.Item1.Results[1];
            Assert.That(second.Member.MemberId, Is.Null);
            Assert.That(second.ActivityTimestamp, Is.Zero);
            Assert.That(second.RouteDestinationId, Is.Zero);
        }

        [TestCase(false, HttpStatusCode.OK, "{")]
        [TestCase(true, HttpStatusCode.OK, "{")]
        [TestCase(false, HttpStatusCode.OK, "{\"results\":[{\"member_id\":\"invalid\"}]}")]
        [TestCase(true, HttpStatusCode.OK, "{\"results\":[{\"member_id\":\"invalid\"}]}")]
        [TestCase(false, HttpStatusCode.Forbidden, "{\"results\":[],\"total\":0}")]
        [TestCase(true, HttpStatusCode.Forbidden, "{\"results\":[],\"total\":0}")]
        public async Task InvalidOrRejectedResultUsesTheSdkError(bool asynchronous, HttpStatusCode status, string json)
        {
            _handler.Status = status;
            _handler.Body = json;
            var result = await Request(asynchronous, null);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        private async Task<Tuple<ActivityFeedPage, ResultResponse>> Request(bool asynchronous, ActivityFeedQuery query)
        {
            var manager = new ActivityFeedManagerV5("fixture");
            Tuple<ActivityFeedPage, ResultResponse> result;
            if (asynchronous)
                result = await manager.GetActivitiesAsync(query);
            else
            {
                var page = manager.GetActivities(query, out var error);
                result = Tuple.Create(page, error);
            }

            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/activity/feed"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
            Assert.That(_handler.HasBody, Is.False);
            Assert.That(_handler.LastResponse.DisposeCount, Is.EqualTo(1));
            return result;
        }

        private sealed class FeedHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"results\":[],\"total\":0}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public bool HasBody { get; private set; }
            public ObservedResponse LastResponse { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                HasBody = request.Content != null;
                LastResponse = new ObservedResponse(Status) { Content = new StringContent(Body) };
                return Task.FromResult<HttpResponseMessage>(LastResponse);
            }
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCount { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCount++;
                base.Dispose(disposing);
            }
        }
    }
}