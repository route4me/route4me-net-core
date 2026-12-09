using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDKTest.Examples.Telematics;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TelematicsMemberRegistrationTests
    {
        private const string Credential = "offline-registration-key";
        private const string PrivateMarker = "private-registration-fixture";
        private const long MemberId = 9007199254740993L;
        private const string Endpoint = "https://api.route4me.com/api.v4/telematics/register.php?member_id=9007199254740993";
        private const string SuccessBody = """
            {"api_token":"opaque-returned-token","created_at":"2026-01-02T03:04:05.123+01:00",
             "updated_at":"unchanged text","id":9007199254740995,"unrecognized":["ignored"]}
            """;

        private Func<HttpMessageHandler> _oldFactory;
        private int _oldRetryCount;
        private CaptureHandler _handler;
        private int _factoryCalls;

        [SetUp]
        public void SetUp()
        {
            _oldFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _oldRetryCount = Route4MeConfig.RetryCount;
            _handler = new CaptureHandler();
            _factoryCalls = 0;
            Route4MeConfig.HttpMessageHandlerFactory = () =>
            {
                _factoryCalls++;
                return _handler;
            };
            Route4MeConfig.RetryCount = 3;
        }

        [TearDown]
        public void TearDown()
        {
            _handler.ReleaseSend.TrySetResult(true);
            Route4MeConfig.HttpMessageHandlerFactory = _oldFactory;
            Route4MeConfig.RetryCount = _oldRetryCount;
            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RegistersMemberAndPreservesReturnedFields(bool asynchronous)
        {
            var result = await Register(asynchronous).ConfigureAwait(false);
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.ApiToken, Is.EqualTo("opaque-returned-token"));
            Assert.That(result.Item1.CreatedAt, Is.EqualTo("2026-01-02T03:04:05.123+01:00"));
            Assert.That(result.Item1.UpdatedAt, Is.EqualTo("unchanged text"));
            Assert.That(result.Item1.Id, Is.EqualTo(9007199254740995L));
            AssertSingleRequest();
        }

        [TestCase(302, false)]
        [TestCase(302, true)]
        [TestCase(401, false)]
        [TestCase(401, true)]
        [TestCase(503, false)]
        [TestCase(503, true)]
        public async Task HttpFailurePreservesStatusWithoutLeakingDetails(int status, bool asynchronous)
        {
            _handler.Status = (HttpStatusCode)status;
            _handler.Body = PrivateMarker;
            var result = await Register(asynchronous).ConfigureAwait(false);
            var code = status.ToString(System.Globalization.CultureInfo.InvariantCulture);
            AssertFailure(result, "Telematics registration request failed (HTTP " + code + ").");
            AssertSingleRequest();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MalformedBodyNeverCreatesARegistration(bool asynchronous)
        {
            _handler.Body = "<" + PrivateMarker + ">";
            AssertFailure(await Register(asynchronous).ConfigureAwait(false), "Telematics registration response could not be read.");
            AssertSingleRequest();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task TransportFailureDoesNotReplayRegistration(bool asynchronous)
        {
            _handler.ThrowOnSend = true;
            AssertFailure(await Register(asynchronous).ConfigureAwait(false), "Telematics registration request failed.");
            AssertSingleRequest();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task InvalidRequestsMakeNoCall(bool asynchronous)
        {
            AssertFailure(await Register(asynchronous, memberId: 0).ConfigureAwait(false), "Member ID must be positive.");
            AssertFailure(await Register(asynchronous, credential: "").ConfigureAwait(false), "A Route4Me API key is required.");
            Assert.That(_handler.Requests, Is.Empty);
            Assert.That(_factoryCalls, Is.Zero);
        }

        [Test]
        public async Task CancellationBeforeSendMakesNoCall()
        {
            var token = new CancellationToken(canceled: true);
            AssertFailure(await Register(true, cancellationToken: token).ConfigureAwait(false),
                "Telematics registration request was canceled or timed out.");
            Assert.That(_handler.Requests, Is.Empty);
            Assert.That(_factoryCalls, Is.Zero);
        }

        [Test]
        public async Task CancellationDuringSendDoesNotReplayRegistration()
        {
            _handler.WaitForCancellation = true;
            using (var cancellation = new CancellationTokenSource())
            {
                var pending = Register(true, cancellationToken: cancellation.Token);
                try
                {
                    await _handler.SendStarted.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                    cancellation.Cancel();
                    AssertFailure(await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false),
                        "Telematics registration request was canceled or timed out.");
                    AssertSingleRequest();
                }
                finally
                {
                    _handler.ReleaseSend.TrySetResult(true);
                }
            }
        }

        [Test]
        public async Task NullFactoryResultFailsBeforeChoosingTransport()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                Route4MeConfig.HttpMessageHandlerFactory = () =>
                {
                    _factoryCalls++;
                    // Prevent a live send even if the SDK mistakenly selects its default transport.
                    cancellation.Cancel();
                    return null;
                };

                var result = await Register(true, cancellationToken: cancellation.Token).ConfigureAwait(false);
                AssertFailure(result, "Telematics registration request failed.");
                Assert.That(_factoryCalls, Is.EqualTo(1));
                Assert.That(_handler.Requests, Is.Empty);
            }
        }

        [TestCase(HttpStatusCode.OK, true, "Registration token received.", TestName = "ExampleReceivesToken")]
        [TestCase(HttpStatusCode.OK, false, "No registration token returned.", TestName = "ExampleReceivesNoToken")]
        [TestCase(HttpStatusCode.BadRequest, false, "Registration request failed.", TestName = "ExampleRequestFails")]
        public async Task ExamplePrintsOnlyTheOutcome(HttpStatusCode status, bool hasToken, string expectedMessage)
        {
            _handler.Status = status;
            if (!hasToken) _handler.Body = "{\"id\":1,\"detail\":\"" + PrivateMarker + "\"}";
            using (var output = new StringWriter())
            {
                var received = await RegisterTelematicsMemberExample.RunAsync(Credential, MemberId, output)
                    .ConfigureAwait(false);
                Assert.That(received, Is.EqualTo(status == HttpStatusCode.OK && hasToken));
                Assert.That(output.ToString(), Is.EqualTo(expectedMessage + output.NewLine));
            }
            AssertSingleRequest();
        }

        private static Task<Tuple<TelematicsRegisterMemberResponse, string>> Register(bool asynchronous,
            long memberId = MemberId, string credential = Credential, CancellationToken cancellationToken = default)
        {
            var manager = new Route4MeManager(credential);
            if (asynchronous) return manager.RegisterTelematicsMemberByIdAsync(memberId, cancellationToken);
            var member = manager.RegisterTelematicsMemberById(memberId, out var error);
            return Task.FromResult(Tuple.Create(member, error));
        }

        private void AssertSingleRequest()
        {
            Assert.That(_factoryCalls, Is.EqualTo(1));
            var request = _handler.Requests.Single();
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(request.RequestUri.AbsoluteUri, Is.EqualTo(Endpoint));
            Assert.That(request.Content, Is.Null);
            Assert.That(request.Headers.Authorization.Scheme, Is.EqualTo("Bearer"));
            Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo(Credential));
            Assert.That(request.Headers.Contains("Cookie"), Is.False);
            Assert.That(_handler.RedirectsEnabled, Is.False);
            Assert.That(_handler.CookiesEnabled, Is.False);
            Assert.That(_handler.Disposed, Is.True);
        }

        private static void AssertFailure(Tuple<TelematicsRegisterMemberResponse, string> result, string expectedError)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.EqualTo(expectedError));
        }

        private sealed class CaptureHandler : DelegatingHandler
        {
            private readonly List<HttpRequestMessage> _requests = new List<HttpRequestMessage>();

            public CaptureHandler() : base(new HttpClientHandler()) { }

            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = SuccessBody;
            public bool ThrowOnSend { get; set; }
            public bool WaitForCancellation { get; set; }
            public bool RedirectsEnabled { get; private set; }
            public bool CookiesEnabled { get; private set; }
            public bool Disposed { get; private set; }
            public TaskCompletionSource<bool> SendStarted { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> ReleaseSend { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public IReadOnlyList<HttpRequestMessage> Requests => _requests;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                _requests.Add(request);
                var inner = (HttpClientHandler)InnerHandler;
                RedirectsEnabled = inner.AllowAutoRedirect;
                CookiesEnabled = inner.UseCookies;
                SendStarted.TrySetResult(true);
                if (ThrowOnSend) throw new HttpRequestException(PrivateMarker);
                if (WaitForCancellation)
                    await ReleaseSend.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

                var response = new HttpResponseMessage(Status)
                {
                    Content = new StringContent(Body, Encoding.UTF8, "application/json"),
                    ReasonPhrase = PrivateMarker
                };
                if (Status == HttpStatusCode.Redirect)
                    response.Headers.Location = new Uri("https://redirect.invalid/registration");
                return response;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}
