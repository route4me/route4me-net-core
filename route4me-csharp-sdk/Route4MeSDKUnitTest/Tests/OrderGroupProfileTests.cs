using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Polly;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderGroupProfileTests
    {
        private const string Key = "offline-profile-key";
        private const string GroupId = "9007199254740993 /+?&\u96EA";
        private const string ProfileId = "profile \"quoted\"";
        private Func<HttpMessageHandler> _previousFactory;
        private TimeSpan _previousTimeout;
        private int _previousRetryCount;
        private Action<Exception, TimeSpan, int, Context> _previousRetry;
        private readonly List<CaptureHandler> _handlers = new List<CaptureHandler>();
        private HttpStatusCode _status;
        private string _body;
        private Encoding _encoding;
        private int _fault;
        private bool _gate;
        private int _retryCalls;
        private TaskCompletionSource<bool> _bodyEntered;
        private TaskCompletionSource<bool> _releaseBody;

        [SetUp]
        public void SetUp()
        {
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousTimeout = Route4MeConfig.HttpTimeout;
            _previousRetryCount = Route4MeConfig.RetryCount;
            _previousRetry = Route4MeConfig.OnRetry;
            _handlers.Clear();
            _status = HttpStatusCode.OK;
            _body = "{\"status\":true,\"unknown\":{\"id\":9007199254740993,\"date\":\"2026-01-01T12:00:00Z\"}}";
            _encoding = Encoding.UTF8;
            _fault = -1;
            _gate = false;
            _retryCalls = 0;
            _bodyEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _releaseBody = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Route4MeConfig.HttpTimeout = TimeSpan.FromSeconds(30);
            Route4MeConfig.RetryCount = 5;
            Route4MeConfig.OnRetry = (exception, delay, attempt, context) => _retryCalls++;
            Route4MeConfig.HttpMessageHandlerFactory = () =>
            {
                var handler = new CaptureHandler(this);
                _handlers.Add(handler);
                return handler;
            };
        }

        [TearDown]
        public void TearDown()
        {
            _releaseBody.TrySetResult(true);
            Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            Route4MeConfig.HttpTimeout = _previousTimeout;
            Route4MeConfig.RetryCount = _previousRetryCount;
            Route4MeConfig.OnRetry = _previousRetry;
            foreach (var handler in _handlers) handler.Dispose();
        }

        [TestCase(0, false, TestName = "Success_0_Sync")]
        [TestCase(0, true, TestName = "Success_0_Async")]
        [TestCase(1, false, TestName = "Success_1_Sync")]
        [TestCase(1, true, TestName = "Success_1_Async")]
        [TestCase(2, false, TestName = "Success_2_Sync")]
        [TestCase(2, true, TestName = "Success_2_Async")]
        [TestCase(3, false, TestName = "Success_3_Sync")]
        [TestCase(3, true, TestName = "Success_3_Async")]
        public async Task Success(int scenario, bool asynchronous)
        {
            if (scenario == 1)
            {
                _body = "plain \u96EA\r\n";
                _encoding = Encoding.Unicode;
            }
            else if (scenario == 2)
            {
                _body = string.Empty;
                _status = HttpStatusCode.NoContent;
            }
            else if (scenario == 3) _body = " {\"status\":false,\"future\":[null,0,false]} \n";
            var result = await Assign(new OrderManagerV5(Key), asynchronous).ConfigureAwait(false);
            Assert.That(result.Item1, Is.EqualTo(_body));
            Assert.That(result.Item2, Is.Null);
            AssertWire(_handlers.Single());
            AssertReleased(_handlers.Single());
        }

        [TestCase(302, false, TestName = "Http_302_Sync")]
        [TestCase(302, true, TestName = "Http_302_Async")]
        [TestCase(400, false, TestName = "Http_400_Sync")]
        [TestCase(400, true, TestName = "Http_400_Async")]
        [TestCase(503, false, TestName = "Http_503_Sync")]
        [TestCase(503, true, TestName = "Http_503_Async")]
        public async Task HttpFailure(int status, bool asynchronous)
        {
            _status = (HttpStatusCode)status;
            _body = "private-server-message";
            var result = await Assign(new OrderManagerV5(Key), asynchronous).ConfigureAwait(false);
            AssertFailure(result, status);
            Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Order group profile assignment failed (HTTP " + status + ")." }));
            AssertWire(_handlers.Single());
            AssertReleased(_handlers.Single());
            Assert.That(_retryCalls, Is.Zero);
        }

        [TestCase(0, false, TestName = "Fault_0_Sync")]
        [TestCase(0, true, TestName = "Fault_0_Async")]
        [TestCase(1, false, TestName = "Fault_1_Sync")]
        [TestCase(1, true, TestName = "Fault_1_Async")]
        public async Task Fault(int fault, bool asynchronous)
        {
            _fault = fault;
            var result = await Assign(new OrderManagerV5(Key), asynchronous).ConfigureAwait(false);
            AssertFailure(result, 0);
            Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Order group profile assignment failed." }));
            AssertWire(_handlers.Single());
            AssertReleased(_handlers.Single());
            Assert.That(_retryCalls, Is.Zero);
        }

        [TestCase(false, TestName = "Invalid_Sync")]
        [TestCase(true, TestName = "Invalid_Async")]
        public async Task InvalidInputs(bool asynchronous)
        {
            var manager = new OrderManagerV5(Key);
            foreach (var value in new[] { null, "", " \t" })
            {
                AssertFailure(await Assign(manager, asynchronous, value, ProfileId).ConfigureAwait(false), 0);
                AssertFailure(await Assign(manager, asynchronous, GroupId, value).ConfigureAwait(false), 0);
                AssertFailure(await Assign(new OrderManagerV5(value), asynchronous).ConfigureAwait(false), 0);
            }
            Assert.That(_handlers, Is.Empty);
        }

        [Test]
        public async Task RepeatedCalls()
        {
            var manager = new OrderManagerV5(Key);
            Assert.That((await Assign(manager, false).ConfigureAwait(false)).Item2, Is.Null);
            Assert.That((await Assign(manager, true).ConfigureAwait(false)).Item2, Is.Null);
            Assert.That(_handlers.Count, Is.EqualTo(2));
            foreach (var handler in _handlers)
            {
                AssertWire(handler);
                AssertReleased(handler);
            }
        }

        [Test]
        public async Task AsyncWaitsForCompleteText()
        {
            _gate = true;
            var pending = new OrderManagerV5(Key).AssignOptimizationProfileToOrderGroupAsync(GroupId, ProfileId);
            try
            {
                await AssertBodyPending(pending).ConfigureAwait(false);
            }
            finally
            {
                _releaseBody.TrySetResult(true);
            }
            var result = await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Assert.That(result.Item1, Is.EqualTo(_body));
            Assert.That(result.Item2, Is.Null);
            AssertReleased(_handlers.Single());
        }

        [Test]
        public async Task CancellationBeforeSend()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                var result = await new OrderManagerV5(Key).AssignOptimizationProfileToOrderGroupAsync(GroupId,
                    ProfileId, cancellation.Token).ConfigureAwait(false);
                AssertFailure(result, 0);
                Assert.That(_handlers, Is.Empty);
            }
        }

        [Test]
        public async Task CancellationDuringBody()
        {
            _gate = true;
            using (var cancellation = new CancellationTokenSource())
            {
                var pending = new OrderManagerV5(Key).AssignOptimizationProfileToOrderGroupAsync(GroupId,
                    ProfileId, cancellation.Token);
                try
                {
                    await AssertBodyPending(pending).ConfigureAwait(false);
                    cancellation.Cancel();
                    var result = await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                    AssertFailure(result, 0);
                    Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Order group profile assignment was canceled or timed out." }));
                    AssertReleased(_handlers.Single());
                }
                finally
                {
                    _releaseBody.TrySetResult(true);
                }
            }
        }

        [TestCase(false, TestName = "Example_Sync")]
        [TestCase(true, TestName = "Example_Async")]
        public async Task Example(bool asynchronous)
        {
            foreach (var status in new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest })
            {
                _status = status;
                Tuple<string, ResultResponse> result;
                if (asynchronous) result = await OrderGroupProfileExample.AssignAsync(Key, GroupId, ProfileId).ConfigureAwait(false);
                else
                {
                    var text = OrderGroupProfileExample.Assign(Key, GroupId, ProfileId, out var error);
                    result = Tuple.Create(text, error);
                }
                if (status == HttpStatusCode.OK)
                {
                    Assert.That(result.Item1, Is.EqualTo(_body));
                    Assert.That(result.Item2, Is.Null);
                }
                else AssertFailure(result, 400);
                AssertWire(_handlers.Last());
                AssertReleased(_handlers.Last());
            }
        }

        private static Task<Tuple<string, ResultResponse>> Assign(OrderManagerV5 manager, bool asynchronous,
            string groupId = GroupId, string profileId = ProfileId)
        {
            if (asynchronous) return manager.AssignOptimizationProfileToOrderGroupAsync(groupId, profileId);
            var text = manager.AssignOptimizationProfileToOrderGroup(groupId, profileId, out var error);
            return Task.FromResult(Tuple.Create(text, error));
        }

        private async Task AssertBodyPending(Task<Tuple<string, ResultResponse>> pending)
        {
            var completed = await Task.WhenAny(pending, _bodyEntered.Task).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Assert.That(completed, Is.SameAs(_bodyEntered.Task));
            Assert.That(pending.IsCompleted, Is.False);
        }

        private static void AssertFailure(Tuple<string, ResultResponse> result, int code)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Code, Is.EqualTo(code));
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
        }

        private static void AssertWire(CaptureHandler handler)
        {
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(handler.Request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.Request.RequestUri.AbsoluteUri, Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/orders/aggregation/assign-optimization-profile"));
            Assert.That(handler.Request.Headers.Authorization.Scheme, Is.EqualTo("Bearer"));
            Assert.That(handler.Request.Headers.Authorization.Parameter, Is.EqualTo(Key));
            Assert.That(handler.Request.Content.Headers.ContentType.MediaType, Is.EqualTo("application/json"));
            Assert.That(handler.Request.Content.Headers.ContentType.CharSet, Is.EqualTo("utf-8").IgnoreCase);
            Assert.That(handler.Body.Count, Is.EqualTo(2));
            Assert.That(handler.Body["group_id"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)handler.Body["group_id"], Is.EqualTo(GroupId));
            Assert.That(handler.Body["optimization_profile_id"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)handler.Body["optimization_profile_id"], Is.EqualTo(ProfileId));
            Assert.That(handler.Redirects, Is.False);
            Assert.That(handler.Cookies, Is.False);
        }

        private static void AssertReleased(CaptureHandler handler)
        {
            Assert.That(handler.Disposed, Is.True);
            Assert.Throws<ObjectDisposedException>(() => handler.Request.Content = null);
            Assert.ThrowsAsync<ObjectDisposedException>(async () => { await handler.Request.Content.ReadAsStringAsync().ConfigureAwait(false); });
            if (handler.Response == null) return;
            Assert.That(handler.Response.Disposed, Is.True);
            Assert.That(handler.ResponseBody.Disposed, Is.True);
        }

        private sealed class CaptureHandler : DelegatingHandler
        {
            private readonly OrderGroupProfileTests _fixture;
            public CaptureHandler(OrderGroupProfileTests fixture) : base(new HttpClientHandler()) { _fixture = fixture; }
            public int Calls { get; private set; }
            public bool Disposed { get; private set; }
            public bool Redirects { get; private set; }
            public bool Cookies { get; private set; }
            public HttpRequestMessage Request { get; private set; }
            public JObject Body { get; private set; }
            public OwnedResponse Response { get; private set; }
            public OwnedContent ResponseBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                Request = request;
                Body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                Redirects = ((HttpClientHandler)InnerHandler).AllowAutoRedirect;
                Cookies = ((HttpClientHandler)InnerHandler).UseCookies;
                if (_fixture._fault == 0) throw new HttpRequestException("private-transport-message");
                ResponseBody = new OwnedContent(_fixture);
                Response = new OwnedResponse(_fixture._status) { Content = ResponseBody };
                if (_fixture._status == HttpStatusCode.Redirect)
                    Response.Headers.Location = new Uri("https://assignment-target.invalid/other");
                return Response;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class OwnedResponse : HttpResponseMessage
        {
            public OwnedResponse(HttpStatusCode status) : base(status) { }
            public bool Disposed { get; private set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class OwnedContent : HttpContent
        {
            private readonly OrderGroupProfileTests _fixture;
            private readonly byte[] _bytes;
            public OwnedContent(OrderGroupProfileTests fixture)
            {
                _fixture = fixture;
                _bytes = fixture._encoding.GetBytes(fixture._body);
                Headers.ContentType = new MediaTypeHeaderValue("text/plain") { CharSet = fixture._encoding.WebName };
            }
            public bool Disposed { get; private set; }
            protected override bool TryComputeLength(out long length) { length = _bytes.Length; return true; }
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => WriteBody(stream, CancellationToken.None);
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context, CancellationToken token) => WriteBody(stream, token);
            private async Task WriteBody(Stream stream, CancellationToken token)
            {
                _fixture._bodyEntered.TrySetResult(true);
                if (_fixture._gate) await _fixture._releaseBody.Task.WaitAsync(token).ConfigureAwait(false);
                if (_fixture._fault == 1) throw new IOException("private-body-read-message");
                await stream.WriteAsync(_bytes, 0, _bytes.Length, token).ConfigureAwait(false);
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}