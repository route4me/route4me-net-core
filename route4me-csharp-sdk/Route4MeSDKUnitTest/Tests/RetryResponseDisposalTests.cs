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

using NUnit.Framework;

using Polly;
using Polly.CircuitBreaker;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RetryResponseDisposalTests
    {
        // Only responses discarded by retries are owned here; final manager owners are a separate change.
        private const int ExpectedDiscardedDisposals = 1;
        private const string Origin = "https://wh.route4me.com";
        private const string SuccessBody = "{\"vehicle_id\":\"offline-vehicle\",\"vehicle_alias\":\"synthetic\"}";
        private Func<HttpMessageHandler> _savedFactory;
        private int _savedRetries;
        private TimeSpan _savedDelay;
        private bool _savedBreaker;
        private int _savedThreshold;
        private TimeSpan _savedBreakDuration;
        private Action<Exception, TimeSpan, int, Context> _savedRetryCallback;
        private Action<Exception, TimeSpan> _savedBreakCallback;
        private IDictionary _cache;
        private object _cacheLock;
        private object _savedClient;
        private CaptureHandler _handler;
        private readonly List<ResponseProbe> _responses = new List<ResponseProbe>();
        private readonly List<int> _callbacks = new List<int>();

        [SetUp]
        public void InstallSyntheticTransport()
        {
            _savedFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _savedRetries = Route4MeConfig.RetryCount;
            _savedDelay = Route4MeConfig.RetryInitialDelay;
            _savedBreaker = Route4MeConfig.EnableCircuitBreaker;
            _savedThreshold = Route4MeConfig.CircuitBreakerFailureThreshold;
            _savedBreakDuration = Route4MeConfig.CircuitBreakerDuration;
            _savedRetryCallback = Route4MeConfig.OnRetry;
            _savedBreakCallback = Route4MeConfig.OnCircuitBreakerOpen;
            Route4MeConfig.RetryCount = 2;
            Route4MeConfig.RetryInitialDelay = TimeSpan.FromMilliseconds(1);
            Route4MeConfig.EnableCircuitBreaker = false;
            Route4MeConfig.OnCircuitBreakerOpen = null;
            _responses.Clear();
            _callbacks.Clear();
            _handler = new CaptureHandler(this);
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            lock (_cacheLock)
            {
                _savedClient = _cache[Origin];
                _cache.Remove(Origin);
            }
            Route4MeConfig.OnRetry = ObserveRetry;
        }

        [TearDown]
        public void RestoreSyntheticTransport()
        {
            try
            {
                lock (_cacheLock)
                {
                    var client = _cache[Origin];
                    _cache.Remove(Origin);
                    if (_savedClient != null) _cache[Origin] = _savedClient;
                    if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                }
                foreach (var response in _responses)
                {
                    response.ThrowOnDispose = false;
                    ((ContentProbe)response.Content).ThrowOnDispose = false;
                    if (response.DisposeCalls == 0) response.Dispose();
                }
                _handler.Dispose();
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = _savedFactory;
                Route4MeConfig.RetryCount = _savedRetries;
                Route4MeConfig.RetryInitialDelay = _savedDelay;
                Route4MeConfig.EnableCircuitBreaker = _savedBreaker;
                Route4MeConfig.CircuitBreakerFailureThreshold = _savedThreshold;
                Route4MeConfig.CircuitBreakerDuration = _savedBreakDuration;
                Route4MeConfig.OnRetry = _savedRetryCallback;
                Route4MeConfig.OnCircuitBreakerOpen = _savedBreakCallback;
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task PublicGetRetriesDiscardOnlyIntermediateResponses(int scenario)
        {
            _handler.FailureStatus = (HttpStatusCode)new[] { 408, 429, 500, 503 }[scenario / 2];
            var result = await CallPublic(scenario % 2 != 0, false);
            AssertSuccess(result);
            Assert.That(_handler.Calls, Is.EqualTo(3));
            Assert.That(_callbacks, Is.EqualTo(new[] { 1, 2 }));
            AssertOwners(2, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PublicPostRetriesPreserveRequestContent(int scenario)
        {
            _handler.FailureStatus = scenario < 2 ? (HttpStatusCode)429 : HttpStatusCode.ServiceUnavailable;
            var result = await CallPublic(scenario % 2 != 0, true);
            AssertSuccess(result);
            Assert.That(_handler.Bodies.Count, Is.EqualTo(3));
            Assert.That(_handler.Bodies[0], Does.Contain("synthetic-input"));
            Assert.That(_handler.Bodies, Is.All.EqualTo(_handler.Bodies[0]));
            foreach (var content in _handler.RequestContents)
                Assert.That(await content.ReadAsStringAsync(), Is.EqualTo(_handler.Bodies[0]));
            AssertOwners(2, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PublicGetExhaustionPreservesFinalResponseAndError(int scenario)
        {
            _handler.FailureStatus = scenario < 2 ? (HttpStatusCode)429 : HttpStatusCode.ServiceUnavailable;
            _handler.Failures = 3;
            var result = await CallPublic(scenario % 2 != 0, false);
            AssertFailure(result);
            Assert.That(result.Item2.Messages["RetryExhausted"][0], Does.Contain("2 retry attempts"));
            Assert.That(_handler.Calls, Is.EqualTo(3));
            Assert.That(_callbacks, Is.EqualTo(new[] { 1, 2 }));
            AssertOwners(2, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PublicGetNonRetryAndDisabledRetryKeepResponse(int scenario)
        {
            if (scenario >= 2) Route4MeConfig.RetryCount = 0;
            _handler.FailureStatus = scenario < 2 ? HttpStatusCode.BadRequest : HttpStatusCode.ServiceUnavailable;
            var result = await CallPublic(scenario % 2 != 0, false);
            AssertFailure(result);
            Assert.That(_handler.Calls, Is.EqualTo(1));
            Assert.That(_callbacks, Is.Empty);
            AssertOwners(0, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task PublicCallbackFailurePreservesError(int scenario)
        {
            Route4MeConfig.OnRetry = (exception, delay, attempt, context) =>
            {
                ObserveRetry(exception, delay, attempt, context);
                throw new InvalidOperationException("synthetic callback failure");
            };
            var result = await CallPublic(scenario != 0, false);
            AssertFailure(result);
            Assert.That(result.Item2.Messages["Error"][0], Is.EqualTo("synthetic callback failure"));
            Assert.That(_handler.Calls, Is.EqualTo(1));
            AssertOwners(1, false);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task PublicParseFailurePreservesErrorAndFinalResponse(int scenario)
        {
            _handler.FinalBody = "{";
            var result = await CallPublic(scenario != 0, false);
            AssertFailure(result);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            AssertOwners(2, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ExceptionRetriesKeepTheirExceptionContextAndFinalResult(int scenario)
        {
            Exception failure = scenario < 2 ? (Exception)new HttpRequestException("synthetic transport failure")
                : new TaskCanceledException("synthetic transport cancellation");
            var context = new Context("offline-response-ownership");
            var attempts = 0;
            Route4MeConfig.OnRetry = (exception, delay, attempt, actualContext) =>
            {
                Assert.That(exception, Is.SameAs(failure));
                Assert.That(actualContext, Is.SameAs(context));
                AssertDelay(delay, attempt);
                _callbacks.Add(attempt);
            };
            var result = await ExecuteFresh(scenario % 2 != 0, false, () =>
            {
                if (++attempts < 3) throw failure;
                return NewResponse(HttpStatusCode.OK, SuccessBody);
            }, context, CancellationToken.None);
            Assert.That(result, Is.SameAs(_responses[0]));
            Assert.That(attempts, Is.EqualTo(3));
            Assert.That(_callbacks, Is.EqualTo(new[] { 1, 2 }));
            AssertOwners(0, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task PolicyFinalResponseRemainsReadableAndUndisposed(int scenario)
        {
            var status = scenario < 2 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.BadRequest;
            var result = await ExecuteFresh(scenario % 2 != 0, false,
                () => NewResponse(status, SuccessBody), new Context(), CancellationToken.None);
            Assert.That(result, Is.SameAs(_responses[_responses.Count - 1]));
            Assert.That(result.StatusCode, Is.EqualTo(status));
            Assert.That(await result.Content.ReadAsStringAsync(), Is.EqualTo(SuccessBody));
            AssertOwners(scenario < 2 ? 2 : 0, true);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task CancellationAfterCallbackKeepsCancellation(int scenario)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                Route4MeConfig.OnRetry = (exception, delay, attempt, context) =>
                {
                    ObserveRetry(exception, delay, attempt, context);
                    cancellation.Cancel();
                };
                Exception failure = null;
                try
                {
                    await ExecuteFresh(scenario != 0, false,
                        () => NewResponse(HttpStatusCode.ServiceUnavailable, SuccessBody),
                        new Context(), cancellation.Token);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                Assert.That(failure, Is.InstanceOf<OperationCanceledException>());
                Assert.That(_callbacks, Is.EqualTo(new[] { 1 }));
                AssertOwners(1, false);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task CircuitOpeningPreservesCallbacksAndError(int scenario)
        {
            Route4MeConfig.EnableCircuitBreaker = true;
            Route4MeConfig.CircuitBreakerFailureThreshold = 1;
            Route4MeConfig.CircuitBreakerDuration = TimeSpan.FromMinutes(1);
            var breaks = 0;
            Route4MeConfig.OnCircuitBreakerOpen = (exception, duration) =>
            {
                Assert.That(exception, Is.Null);
                Assert.That(duration, Is.EqualTo(TimeSpan.FromMinutes(1)));
                Assert.That(_responses[0].DisposeCalls, Is.Zero);
                breaks++;
            };
            Exception failure = null;
            try
            {
                await ExecuteFresh(scenario != 0, true,
                    () => NewResponse(HttpStatusCode.ServiceUnavailable, SuccessBody),
                    new Context(), CancellationToken.None);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            Assert.That(failure, Is.InstanceOf<BrokenCircuitException>());
            Assert.That(breaks, Is.EqualTo(1));
            Assert.That(_callbacks, Is.EqualTo(new[] { 1 }));
            AssertOwners(1, false);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task CleanupFailureDoesNotReplaceRetryOrCallbackOutcome(int scenario)
        {
            _handler.ThrowOnResponseDispose = scenario < 4;
            _handler.ThrowOnContentDispose = scenario >= 4;
            if (scenario % 4 >= 2)
            {
                Route4MeConfig.OnRetry = (exception, delay, attempt, context) =>
                {
                    ObserveRetry(exception, delay, attempt, context);
                    throw new InvalidOperationException("synthetic callback failure");
                };
            }
            var result = await CallPublic(scenario % 2 != 0, false);
            if (scenario % 4 < 2)
            {
                AssertSuccess(result);
                AssertOwners(2, true);
            }
            else
            {
                AssertFailure(result);
                Assert.That(result.Item2.Messages["Error"][0], Is.EqualTo("synthetic callback failure"));
                AssertOwners(1, false);
            }
        }

        private void ObserveRetry(Exception exception, TimeSpan delay, int attempt, Context context)
        {
            Assert.That(exception, Is.Null);
            Assert.That(context, Is.Not.Null);
            AssertDelay(delay, attempt);
            var response = _responses[_responses.Count - 1];
            Assert.That(response.DisposeCalls, Is.Zero, "Callback observes the still-readable response.");
            Assert.That(response.Content.ReadAsStringAsync().GetAwaiter().GetResult(), Is.EqualTo(SuccessBody));
            _callbacks.Add(attempt);
        }

        private static void AssertDelay(TimeSpan delay, int attempt)
        {
            var nominal = Route4MeConfig.RetryInitialDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
            Assert.That(delay.TotalMilliseconds, Is.InRange(nominal * 0.8 - 0.001, nominal * 1.2 + 0.001));
        }

        private async Task<Tuple<Vehicle, ResultResponse>> CallPublic(bool useAsync, bool post)
        {
            var manager = new VehicleManagerV5("");
            var input = new Vehicle { VehicleAlias = "synthetic-input" };
            if (useAsync)
                return post ? await manager.CreateVehicleAsync(input) : await manager.GetVehicleByIdAsync("offline-vehicle");
            ResultResponse error;
            var value = post ? manager.CreateVehicle(input, out error) : manager.GetVehicleById("offline-vehicle", out error);
            return Tuple.Create(value, error);
        }

        private static void AssertSuccess(Tuple<Vehicle, ResultResponse> result)
        {
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.VehicleId, Is.EqualTo("offline-vehicle"));
            Assert.That(result.Item1.VehicleAlias, Is.EqualTo("synthetic"));
        }

        private static void AssertFailure(Tuple<Vehicle, ResultResponse> result)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        private void AssertOwners(int discarded, bool hasFinal)
        {
            Assert.That(_responses.Count, Is.EqualTo(discarded + (hasFinal ? 1 : 0)));
            for (var index = 0; index < _responses.Count; index++)
            {
                var expected = index < discarded ? ExpectedDiscardedDisposals : 0;
                var responseDisposals = _responses[index].DisposeCalls;
                var contentDisposals = ((ContentProbe)_responses[index].Content).DisposeCalls;
                if (index == discarded && hasFinal && _handler.Calls > 0)
                {
                    // Public methods may acquire final-owner scopes independently (#359/#373).
                    // Fresh-policy controls above require the final response to remain readable and undisposed.
                    Assert.That(responseDisposals, Is.InRange(0, 1), "Final manager owner");
                    Assert.That(contentDisposals, Is.EqualTo(responseDisposals), "Final content owner");
                }
                else
                {
                    Assert.That(responseDisposals, Is.EqualTo(expected), "Response owner " + index);
                    Assert.That(contentDisposals, Is.EqualTo(expected), "Content owner " + index);
                }
                TestContext.WriteLine("Owner {0}: response={1}, content={2}, discarded={3}",
                    index, responseDisposals, contentDisposals, index < discarded);
            }
        }

        private ResponseProbe NewResponse(HttpStatusCode status, string body)
        {
            var response = new ResponseProbe(status) { Content = new ContentProbe(body) };
            _responses.Add(response);
            return response;
        }

        private static async Task<HttpResponseMessage> ExecuteFresh(bool useAsync, bool withBreaker,
            Func<HttpResponseMessage> action, Context context, CancellationToken cancellation)
        {
            // Supplemental policy-edge cases use fresh instances; public cases use the unmodified cached policies.
            var type = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.Resilience.HttpResiliencePolicy");
            var method = "Create" + (useAsync ? "Async" : "Sync") + (withBreaker ? "Policy" : "RetryPolicy");
            var policy = type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            if (useAsync)
                return await ((IAsyncPolicy<HttpResponseMessage>)policy).ExecuteAsync((_, token) => Task.FromResult(action()), context, cancellation);
            return ((ISyncPolicy<HttpResponseMessage>)policy).Execute((_, token) => action(), context, cancellation);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            private readonly RetryResponseDisposalTests _owner;
            public CaptureHandler(RetryResponseDisposalTests owner) { _owner = owner; }
            public int Calls { get; private set; }
            public int Failures { get; set; } = 2;
            public HttpStatusCode FailureStatus { get; set; } = HttpStatusCode.ServiceUnavailable;
            public string FinalBody { get; set; } = SuccessBody;
            public bool ThrowOnResponseDispose { get; set; }
            public bool ThrowOnContentDispose { get; set; }
            public List<string> Bodies { get; } = new List<string>();
            public List<HttpContent> RequestContents { get; } = new List<HttpContent>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Assert.That(request.RequestUri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
                Assert.That(request.RequestUri.AbsolutePath, Does.StartWith("/modules/api/v5.0/vehicles"));
                Assert.That(request.RequestUri.Query, Does.Not.Contain("api_key"));
                if (Calls > 0)
                    Assert.That(_owner._responses[Calls - 1].DisposeCalls, Is.EqualTo(ExpectedDiscardedDisposals), "Cleanup precedes the next attempt.");
                Calls++;
                if (request.Content != null)
                {
                    RequestContents.Add(request.Content);
                    Bodies.Add(await request.Content.ReadAsStringAsync());
                }
                var response = _owner.NewResponse(Calls <= Failures ? FailureStatus : HttpStatusCode.OK,
                    Calls <= Failures ? SuccessBody : FinalBody);
                response.RequestMessage = request;
                response.ThrowOnDispose = Calls <= Failures && ThrowOnResponseDispose;
                ((ContentProbe)response.Content).ThrowOnDispose = Calls <= Failures && ThrowOnContentDispose;
                return response;
            }
        }

        private sealed class ResponseProbe : HttpResponseMessage
        {
            public ResponseProbe(HttpStatusCode status) : base(status) { }
            public int DisposeCalls { get; private set; }
            public bool ThrowOnDispose { get; set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
                if (disposing && ThrowOnDispose) throw new InvalidOperationException("synthetic disposal failure");
            }
        }

        private sealed class ContentProbe : StreamContent
        {
            public ContentProbe(string body) : base(new MemoryStream(Encoding.UTF8.GetBytes(body))) { }
            public int DisposeCalls { get; private set; }
            public bool ThrowOnDispose { get; set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
                if (disposing && ThrowOnDispose) throw new InvalidOperationException("synthetic content disposal failure");
            }
        }
    }
}