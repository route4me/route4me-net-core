using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OperationalAssessmentReportSettingsWriteTests
    {
        private const string UserId = "user /?+#&%2F";
        private const string TimestampText = "2026-12-08T12:34:56.1234567Z";
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;
        private OperationalAssessmentReportSettingsManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentReportSettingsManager("synthetic-oa-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PostSendsTheBareObjectAndRetainsTheFlatResponse(bool asyncCall)
        {
            var payload = Payload();
            var before = payload.ToString(Formatting.None);
            handler.Body = "{\"created_at\":4294967296,\"updated_at\":9007199254740993,"
                + "\"report_settings\":{\"ID\":\"reference\"},\"settings_id\":\"settings\",\"user_id\":\"user\","
                + "\"settings\":{\"stop_cost\":0,\"future\":null},\"description\":\"" + TimestampText + "\","
                + "\"unknown\":{\"items\":[0,null,\"" + TimestampText + "\"]}}";
            var result = await Write(true, asyncCall, payload);
            AssertRequest(true);
            Assert.That(handler.RequestBody, Is.EqualTo(before));
            Assert.That(payload.ToString(Formatting.None), Is.EqualTo(before));
            Assert.That(handler.ContentType, Is.EqualTo("application/json; charset=utf-8"));
            Assert.That((long)result["created_at"], Is.EqualTo(4294967296L));
            Assert.That((long)result["updated_at"], Is.EqualTo(9007199254740993L));
            Assert.That((string)result["report_settings"]["ID"], Is.EqualTo("reference"));
            Assert.That((string)result["settings_id"], Is.EqualTo("settings"));
            Assert.That((string)result["user_id"], Is.EqualTo("user"));
            Assert.That((int)result["settings"]["stop_cost"], Is.Zero);
            Assert.That(result["settings"]["future"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(result["description"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)result["unknown"]["items"][2], Is.EqualTo(TimestampText));
            Assert.That(result["unknown"]["items"][2].Type, Is.EqualTo(JTokenType.String));
            AssertDisposed();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task DeleteUsesOneEncodedUserIdAndNoBody(bool asyncCall)
        {
            handler.Body = "{\"message\":\"Report settings was deleted\",\"unknown\":{\"value\":null}}";
            var result = await Write(false, asyncCall);
            AssertRequest(false);
            Assert.That(handler.RequestContent, Is.Null);
            Assert.That((string)result["message"], Is.EqualTo("Report settings was deleted"));
            Assert.That(result["unknown"]["value"].Type, Is.EqualTo(JTokenType.Null));
            AssertDisposed();
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task DoesNotInventLogicalSuccessOrMissingFields(bool post, bool asyncCall)
        {
            handler.Body = "{\"error\":{\"code\":\"synthetic-rejection\"},\"status\":false}";
            var result = await Write(post, asyncCall);
            Assert.That((string)result["error"]["code"], Is.EqualTo("synthetic-rejection"));
            Assert.That((bool)result["status"], Is.False);
            Assert.That(result["message"], Is.Null);
            AssertDisposed();

            handler.Body = "{}";
            result = await Write(post, asyncCall, new JObject());
            Assert.That(result.Count, Is.Zero);
            if (post) Assert.That(handler.RequestBody, Is.EqualTo("{}"));
            AssertDisposed();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InvalidInputsFailBeforeSending(bool asyncCall)
        {
            Assert.ThrowsAsync<ArgumentNullException>(async () =>
            {
                if (asyncCall) await manager.CreateOrUpdateReportSettingsAsync(null);
                else manager.CreateOrUpdateReportSettings(null);
            });
            foreach (var userId in new[] { null, "", " " })
            {
                Assert.ThrowsAsync<ArgumentException>(async () =>
                {
                    if (asyncCall) await manager.DeleteReportSettingsAsync(userId);
                    else manager.DeleteReportSettings(userId);
                });
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void JsonFailuresDisposeBothOwners(bool post, bool asyncCall)
        {
            foreach (var body in new[] { "null", "[]", "not-json", "" })
            {
                handler.Body = body;
                Assert.CatchAsync<JsonException>(async () => await Write(post, asyncCall));
                AssertDisposed();
            }
            Assert.That(handler.Calls, Is.EqualTo(4));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void HttpFailurePrecedesParsingAndIsNotRetried(bool post, bool asyncCall)
        {
            handler.Status = HttpStatusCode.BadRequest;
            foreach (var body in new[] { "{\"settings\":{},\"message\":\"Report settings was deleted\"}", "not-json" })
            {
                handler.Body = body;
                var previousCalls = handler.Calls;
                Assert.ThrowsAsync<HttpRequestException>(async () => await Write(post, asyncCall));
                Assert.That(handler.Calls, Is.EqualTo(previousCalls + 1));
                AssertDisposed();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HonorsPreCanceledWrites(bool post)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await Write(post, true, cancellationToken: cancellation.Token));
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task AsyncWriteKeepsItsRequestAliveUntilDelivery(bool post)
        {
            handler.PauseResponse = true;
            var pending = Write(post, true);
            try
            {
                await Task.WhenAny(pending, handler.Entered.Task);
                Assert.That(handler.Entered.Task.IsCompleted, Is.True);
                Assert.That(pending.IsCompleted, Is.False);
                handler.Request.Method = post ? HttpMethod.Post : HttpMethod.Delete;
                if (post)
                    Assert.That(await handler.RequestContent.ReadAsStringAsync(), Is.EqualTo(handler.RequestBody));
            }
            finally
            {
                handler.Delivery.TrySetResult(true);
            }
            Assert.That(await pending, Is.TypeOf<JObject>());
            AssertDisposed();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TransportFailureDisposesTheRequestWithoutRetry(bool post)
        {
            handler.ThrowOnSend = true;
            Assert.ThrowsAsync<HttpRequestException>(async () => await Write(post, true));
            Assert.That(handler.Calls, Is.EqualTo(1));
            AssertRequestDisposed();
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task CallableWriteExamplesReturnTheOriginalObject(bool post, bool asyncCall)
        {
            handler.Body = "{\"message\":\"synthetic-message\",\"error\":null,\"future\":false}";
            JObject result;
            if (post)
                result = asyncCall
                    ? await ReportSettingsExample.CreateOrUpdateAsync("synthetic-oa-key", Payload())
                    : ReportSettingsExample.CreateOrUpdate("synthetic-oa-key", Payload());
            else
                result = asyncCall
                    ? await ReportSettingsExample.ResetToDefaultsAsync("synthetic-oa-key", UserId)
                    : ReportSettingsExample.ResetToDefaults("synthetic-oa-key", UserId);
            AssertRequest(post);
            Assert.That((string)result["message"], Is.EqualTo("synthetic-message"));
            Assert.That(result["error"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That((bool)result["future"], Is.False);
            AssertDisposed();
        }

        private static JObject Payload()
        {
            return new JObject
            {
                ["user_id"] = UserId,
                ["description"] = TimestampText,
                ["settings"] = new JObject
                {
                    ["stop_cost"] = 0,
                    ["gallon_fuel_cost"] = 0.77m,
                    ["operating_cost_mile"] = JValue.CreateNull()
                },
                ["future"] = new JArray(null, false, "opaque")
            };
        }

        private async Task<JObject> Write(bool post, bool asyncCall, JObject payload = null,
            CancellationToken cancellationToken = default)
        {
            if (post)
                return asyncCall ? await manager.CreateOrUpdateReportSettingsAsync(payload ?? Payload(), cancellationToken)
                    : manager.CreateOrUpdateReportSettings(payload ?? Payload());
            return asyncCall ? await manager.DeleteReportSettingsAsync(UserId, cancellationToken)
                : manager.DeleteReportSettings(UserId);
        }

        private void AssertRequest(bool post)
        {
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/report/settings/"
                + (post ? "" : "?user_id=user%20%2F%3F%2B%23%26%252F")));
            Assert.That(handler.Method, Is.EqualTo(post ? HttpMethod.Post : HttpMethod.Delete));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-oa-key"));
            Assert.That(handler.Accept, Is.EqualTo("application/json"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        private void AssertDisposed()
        {
            Assert.That(handler.Response.DisposeCount, Is.EqualTo(1));
            Assert.That(handler.ResponseContent.DisposeCount, Is.EqualTo(1));
            AssertRequestDisposed();
        }

        private void AssertRequestDisposed()
        {
            Assert.Throws<ObjectDisposedException>(() => handler.Request.Method = HttpMethod.Get);
            if (handler.RequestContent != null)
                Assert.ThrowsAsync<ObjectDisposedException>(async () => await handler.RequestContent.ReadAsStringAsync());
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool PauseResponse { get; set; }
            public bool ThrowOnSend { get; set; }
            public TaskCompletionSource<bool> Entered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> Delivery { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public HttpRequestMessage Request { get; private set; }
            public HttpContent RequestContent { get; private set; }
            public string RequestBody { get; private set; }
            public string ContentType { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string ApiKey { get; private set; }
            public string Accept { get; private set; }
            public int Calls { get; private set; }
            public TrackedResponse Response { get; private set; }
            public TrackedContent ResponseContent { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Request = request;
                RequestContent = request.Content;
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync();
                ContentType = request.Content?.Headers.ContentType?.ToString();
                Uri = request.RequestUri;
                Method = request.Method;
                ApiKey = string.Join(",", request.Headers.GetValues("x-api-key"));
                Accept = request.Headers.Accept.ToString();
                Entered.TrySetResult(true);
                if (PauseResponse) await Delivery.Task.ConfigureAwait(false);
                if (ThrowOnSend) throw new HttpRequestException("Synthetic transport failure.");
                ResponseContent = new TrackedContent(Body);
                Response = new TrackedResponse(Status) { Content = ResponseContent };
                return Response;
            }
        }

        private sealed class TrackedResponse : HttpResponseMessage
        {
            public TrackedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCount { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCount++;
                base.Dispose(disposing);
            }
        }

        private sealed class TrackedContent : StringContent
        {
            public TrackedContent(string body) : base(body) { }
            public int DisposeCount { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCount++;
                base.Dispose(disposing);
            }
        }
    }
}