using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture, NonParallelizable]
    public class OperationalAssessmentDeviceTests
    {
        private const string Key = "test /+&#%2F";
        private const string KeyQuery = "api_key=test%20%2F%2B%26%23%252F";
        private const string Id = "09 /+#%2F";
        private const string EscapedId = "09%20%2F%2B%23%252F";
        private const string Time = "2025-10-20T13:14:15+03:00";
        private const string Field = "{\"new_field\":9223372036854775807,\"seen_at\":\"" + Time + "\"}";
        private Func<HttpMessageHandler> previous;
        private Handler handler;
        private OperationalAssessmentDeviceManager manager;

        [SetUp]
        public void SetUp()
        {
            previous = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new Handler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentDeviceManager(Key);
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previous;
            manager.Dispose();
        }

        [Test]
        public async Task UsesPublishedWireContract([Range(0, 8)] int operation, [Values(false, true)] bool asyncCall)
        {
            var isTrack = operation == 3;
            var isDetail = operation == 4 || operation == 6;
            var isDraw = operation >= 7;
            handler.Response = isTrack ? "[" + Field + "]" :
                "{\"meta\":{\"future\":true},\"data\":" + (isDetail ? Field : "[" + Field + "]")
                + (isDraw ? ",\"draw\":0,\"recordsTotal\":9223372036854775807,\"recordsFiltered\":0" : "") + "}";
            var result = await Read(operation, asyncCall);
            var row = isTrack ? result[0] : isDetail ? result["data"] : result["data"][0];
            Assert.That(row.Value<long>("new_field"), Is.EqualTo(long.MaxValue));
            Assert.That(row["seen_at"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(row.Value<string>("seen_at"), Is.EqualTo(Time));
            if (!isTrack) Assert.That(result["meta"].Value<bool>("future"), Is.True);
            if (isDraw) Assert.That(result.Value<long>("recordsTotal"), Is.EqualTo(long.MaxValue));

            var paths = new[] {
                "user/members/devices", "user/members/9223372036854775807/devices", "user/members/devices/" + EscapedId,
                "user/members/devices/" + EscapedId + "/track", "user/members/devices/" + EscapedId + "/stops/01%2F04",
                "user/telematics-connections?offset=0&limit=9223372036854775807", "user/participants/" + EscapedId + "/telematics-connection/01%2F04",
                "user/telematics-connections", "user/participants/plain" };
            var path = paths[operation];
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/" + path
                + (path.Contains("?") ? "&" : "?") + KeyQuery));
            Assert.That(handler.Method, Is.EqualTo(isDraw ? HttpMethod.Post : HttpMethod.Get));
            Assert.That(handler.Accept, Is.EqualTo("application/json"));
            Assert.That(handler.HasKeyHeader, Is.False);
            Assert.That(handler.Calls, Is.EqualTo(1));
            if (isDraw)
            {
                Assert.That(handler.MediaType, Is.EqualTo("multipart/form-data"));
                CollectionAssert.AreEquivalent(new[] { "start", "length", "draw" }, handler.Fields.Keys);
                Assert.That(handler.Fields["start"], Is.EqualTo("-9223372036854775808"));
                Assert.That(handler.Fields["length"], Is.EqualTo("9223372036854775807"));
                Assert.That(handler.Fields["draw"], Is.EqualTo("0"));
            }
            else Assert.That(handler.MediaType, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task UsesOnlyTheFiltersForTheSelectedDeviceScope(int operation)
        {
            var options = new OperationalAssessmentDeviceListFilters {
                Offset = 0, Limit = 12, Search = "A /&+",
                CreatedTimeFromTs = long.MinValue, CreatedTimeTrimTs = long.MaxValue,
                LastMovedAtFromTs = 10, LastMovedAtTrimTs = 11,
                LastPositionReceivedFromTs = 20, LastPositionReceivedTrimTs = 21 };
            handler.Response = "{\"data\":[]}";
            if (operation == 0) await manager.ListUserMemberDevicesAsync(options, 0);
            if (operation == 1) await manager.ListMemberDevicesAsync(123, options);
            if (operation == 2) await manager.GetUserMemberDeviceAsync(Id, options);
            var expected = "?" + (operation == 0 ? "member_id=0&" : "") + "offset=0&"
                + (operation == 2 ? "" : "limit=12&search=A%20%2F%26%2B&")
                + "created_time_from_ts=-9223372036854775808&created_time_trim_ts=9223372036854775807"
                + "&last_moved_at_from_ts=10&last_moved_at_trim_ts=11&last_position_received_from_ts=20"
                + "&last_position_received_trim_ts=21&" + KeyQuery;
            Assert.That(handler.Uri.Query, Is.EqualTo(expected));
        }

        [Test]
        public void RejectsWrongShapes([Range(0, 8)] int operation)
        {
            handler.Response = operation == 3 ? "{}" : "{\"data\":true}";
            Assert.CatchAsync<JsonException>(async () => await Read(operation, true));
        }

        [TestCase("{\"error\":\"not found\",\"data\":{}}", 4)]
        [TestCase("{\"errors\":[\"denied\"],\"data\":[]}", 5)]
        [TestCase("{\"data\":[],\"draw\":\"0\"}", 7)]
        [TestCase("{\"data\":[],\"recordsFiltered\":null}", 8)]
        public void RejectsServiceErrorsAndInvalidDrawCounters(string body, int operation)
        {
            handler.Response = body;
            Assert.CatchAsync<JsonException>(async () => await Read(operation, true));
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase(".")]
        [TestCase("..")]
        public void RejectsUnusablePathSegmentsBeforeSending(string id)
        {
            Assert.Throws<ArgumentException>(() => manager.GetUserMemberDevice(id));
            Assert.Throws<ArgumentException>(() => manager.GetMemberDeviceStop(Id, id));
            Assert.Throws<ArgumentException>(() => manager.GetParticipantTelematicsConnection(id, Id));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(7)]
        public void PropagatesHttpFailures(int operation)
        {
            handler.Status = HttpStatusCode.Forbidden;
            handler.Response = "{\"data\":[]}";
            Assert.ThrowsAsync<HttpRequestException>(async () => await Read(operation, true));
        }

        [Test]
        public void ForwardsCancellationAndReusesTheManager()
        {
            using (var canceled = new CancellationTokenSource())
            {
                canceled.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await manager.DrawParticipantsPlainAsync(0, 1, 0, canceled.Token));
            }
            handler.Response = "{\"data\":[]}";
            Assert.That(manager.ListTelematicsConnections()["data"], Is.Empty);
            Assert.That(handler.Uri.Query, Is.EqualTo("?" + KeyQuery));
        }

        private async Task<JToken> Read(int operation, bool asyncCall)
        {
            switch (operation)
            {
                case 0: return asyncCall ? await manager.ListUserMemberDevicesAsync() : manager.ListUserMemberDevices();
                case 1: return asyncCall ? await manager.ListMemberDevicesAsync(long.MaxValue) : manager.ListMemberDevices(long.MaxValue);
                case 2: return asyncCall ? await manager.GetUserMemberDeviceAsync(Id) : manager.GetUserMemberDevice(Id);
                case 3: return asyncCall ? await manager.GetMemberDeviceTrackAsync(Id) : manager.GetMemberDeviceTrack(Id);
                case 4: return asyncCall ? await manager.GetMemberDeviceStopAsync(Id, "01/04") : manager.GetMemberDeviceStop(Id, "01/04");
                case 5: return asyncCall ? await manager.ListTelematicsConnectionsAsync(0, long.MaxValue) : manager.ListTelematicsConnections(0, long.MaxValue);
                case 6: return asyncCall ? await manager.GetParticipantTelematicsConnectionAsync(Id, "01/04") : manager.GetParticipantTelematicsConnection(Id, "01/04");
                case 7: return asyncCall ? await manager.DrawTelematicsConnectionsAsync(long.MinValue, long.MaxValue, 0) : manager.DrawTelematicsConnections(long.MinValue, long.MaxValue, 0);
                default: return asyncCall ? await manager.DrawParticipantsPlainAsync(long.MinValue, long.MaxValue, 0) : manager.DrawParticipantsPlain(long.MinValue, long.MaxValue, 0);
            }
        }

        private sealed class Handler : HttpMessageHandler
        {
            internal HttpStatusCode Status = HttpStatusCode.OK;
            internal string Response;
            internal int Calls;
            internal Uri Uri;
            internal HttpMethod Method;
            internal string Accept;
            internal bool HasKeyHeader;
            internal string MediaType;
            internal Dictionary<string, string> Fields = new Dictionary<string, string>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                Accept = request.Headers.Accept.Single().MediaType;
                HasKeyHeader = request.Headers.Contains("x-api-key");
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                Fields.Clear();
                if (request.Content is MultipartFormDataContent form)
                    foreach (var part in form)
                        Fields.Add(part.Headers.ContentDisposition.Name.Trim('"'), await part.ReadAsStringAsync());
                return new HttpResponseMessage(Status) { Content = new StringContent(Response ?? "") };
            }
        }
    }
}
