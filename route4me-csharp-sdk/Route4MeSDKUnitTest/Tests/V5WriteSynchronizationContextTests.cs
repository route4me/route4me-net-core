using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Polly;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Locations;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V5WriteSynchronizationContextTests
    {
        private const string VehicleId = "0123456789ABCDEF0123456789ABCDEF";
        private const string JobId = "db359ae7-ae31-4f36-9ef2-5764fdd29f2a";
        private static readonly AsyncLocal<string> Ambient = new AsyncLocal<string>();
        private int _savedRetries;
        private TimeSpan _savedDelay;
        private TimeSpan _savedTimeout;
        private bool _savedCircuit;
        private Action<Exception, TimeSpan, int, Context> _savedOnRetry;

        public enum Reply { Success, Immediate, BodyYield, Rejected, Malformed, TransportFailure, Canceled, Timeout, Retry, Raw, Supplied, Accepted }
        private enum Caller { Free, Context, Scheduler }

        [SetUp]
        public void SaveConfiguration()
        {
            _savedRetries = Route4MeConfig.RetryCount;
            _savedDelay = Route4MeConfig.RetryInitialDelay;
            _savedTimeout = Route4MeConfig.HttpTimeout;
            _savedCircuit = Route4MeConfig.EnableCircuitBreaker;
            _savedOnRetry = Route4MeConfig.OnRetry;
            Route4MeConfig.RetryInitialDelay = TimeSpan.Zero;
            Route4MeConfig.EnableCircuitBreaker = false;
        }

        [TearDown]
        public void RestoreConfiguration()
        {
            Route4MeConfig.RetryCount = _savedRetries;
            Route4MeConfig.RetryInitialDelay = _savedDelay;
            Route4MeConfig.HttpTimeout = _savedTimeout;
            Route4MeConfig.EnableCircuitBreaker = _savedCircuit;
            Route4MeConfig.OnRetry = _savedOnRetry;
        }

        [TestCase(HttpMethodType.Post)]
        [TestCase(HttpMethodType.Put)]
        [TestCase(HttpMethodType.Patch)]
        [TestCase(HttpMethodType.Delete)]
        public async Task PublicWriteDoesNotPostToCallerContext(HttpMethodType verb)
        {
            var actual = await Observe(verb, true, Caller.Context, Reply.Success);
            AssertEquivalent(actual, await Observe(verb, true, Caller.Free, Reply.Success));
            Assert.That(actual.Posts, Is.Zero);
            Assert.That(actual.HandlerContext, Is.Null);
            Assert.That(actual.HandlerThread, Is.Not.EqualTo(actual.CallerThread));
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [TestCase(HttpMethodType.Post)]
        [TestCase(HttpMethodType.Put)]
        [TestCase(HttpMethodType.Patch)]
        [TestCase(HttpMethodType.Delete)]
        public async Task PublicWriteDoesNotQueueOnCallerScheduler(HttpMethodType verb)
        {
            var actual = await Observe(verb, true, Caller.Scheduler, Reply.Success);
            AssertEquivalent(actual, await Observe(verb, true, Caller.Free, Reply.Success));
            Assert.That(actual.Queued, Is.EqualTo(1));
            Assert.That(actual.HandlerThread, Is.Not.EqualTo(actual.CallerThread));
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [TestCase(HttpMethodType.Post)]
        [TestCase(HttpMethodType.Put)]
        [TestCase(HttpMethodType.Patch)]
        [TestCase(HttpMethodType.Delete)]
        public async Task ContextFreeWriteStartsOnCallerThread(HttpMethodType verb)
        {
            var actual = await Observe(verb, true, Caller.Free, Reply.Success);
            AssertEquivalent(actual, await Observe(verb, false, Caller.Free, Reply.Success));
            Assert.That(actual.HandlerThread, Is.EqualTo(actual.CallerThread));
        }

        [TestCase(HttpMethodType.Post)]
        [TestCase(HttpMethodType.Put)]
        [TestCase(HttpMethodType.Patch)]
        [TestCase(HttpMethodType.Delete)]
        public async Task AsyncControlStillCapturesYieldingHandlerContext(HttpMethodType verb)
        {
            var actual = await Observe(verb, false, Caller.Context, Reply.Success);
            AssertEquivalent(actual, await Observe(verb, false, Caller.Free, Reply.Success));
            Assert.That(actual.Posts, Is.EqualTo(1));
            Assert.That(actual.HandlerContext, Is.TypeOf<RecordingContext>());
        }

        [TestCase(Reply.Immediate)]
        [TestCase(Reply.BodyYield)]
        [TestCase(Reply.Rejected)]
        [TestCase(Reply.Malformed)]
        [TestCase(Reply.TransportFailure)]
        [TestCase(Reply.Canceled)]
        [TestCase(Reply.Timeout)]
        [TestCase(Reply.Raw)]
        [TestCase(Reply.Supplied)]
        public async Task WriteControlsPreserveResultAndError(Reply reply)
        {
            var actual = await Observe(HttpMethodType.Post, true, Caller.Context, reply);
            AssertEquivalent(actual, await Observe(HttpMethodType.Post, true, Caller.Free, reply));
            Assert.That(actual.Posts, Is.Zero);
            if (reply == Reply.BodyYield)
            {
                Assert.That(actual.ContentContext, Is.Null);
                Assert.That(actual.BodySerializations, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task RetryCallbackStaysOnTheOriginalCaller()
        {
            var actual = await Observe(HttpMethodType.Post, true, Caller.Context, Reply.Retry);
            AssertEquivalent(actual, await Observe(HttpMethodType.Post, true, Caller.Free, Reply.Retry));
            Assert.That(actual.Retries, Is.EqualTo(1));
            Assert.That(actual.RetryAttempt, Is.EqualTo(1));
            Assert.That(actual.RetryException, Is.Null);
            Assert.That(actual.RetryThread, Is.EqualTo(actual.CallerThread));
            Assert.That(actual.RetryContext, Is.TypeOf<RecordingContext>());
            Assert.That(actual.Posts, Is.Zero);
        }

        [Test]
        public async Task AcceptedStatusAndAsyncJobIdRemainUnchanged()
        {
            var actual = await Observe(HttpMethodType.Post, true, Caller.Context, Reply.Accepted);
            AssertEquivalent(actual, await Observe(HttpMethodType.Post, true, Caller.Free, Reply.Accepted));
            var asynchronous = await Observe(HttpMethodType.Post, false, Caller.Free, Reply.Accepted);
            Assert.That(asynchronous.Job, Is.EqualTo(JobId));
            Assert.That(asynchronous.ResultJson, Is.EqualTo(actual.ResultJson));
            Assert.That(actual.Posts, Is.Zero);
        }

        private static async Task<Observation> Observe(HttpMethodType verb, bool synchronous, Caller caller, Reply reply)
        {
            var observation = new Observation();
            var context = new RecordingContext();
            var scheduler = new RecordingScheduler();
            Route4MeConfig.RetryCount = reply == Reply.Retry ? 1 : 0;
            Route4MeConfig.HttpTimeout = reply == Reply.Timeout ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(30);
            Route4MeConfig.OnRetry = (exception, delay, attempt, policyContext) =>
            {
                observation.Retries++;
                observation.RetryAttempt = attempt;
                observation.RetryException = exception;
                observation.RetryThread = Thread.CurrentThread.ManagedThreadId;
                observation.RetryContext = SynchronizationContext.Current;
            };
            using (var exchange = new Exchange(observation, verb, reply))
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettingsV5.LocationsList, exchange.SendAsync))
            {
                Func<Task> invoke = () =>
                {
                    var savedContext = SynchronizationContext.Current;
                    var savedAmbient = Ambient.Value;
                    SynchronizationContext.SetSynchronizationContext(caller == Caller.Context ? context : null);
                    Ambient.Value = "synthetic-write";
                    observation.CallerThread = Thread.CurrentThread.ManagedThreadId;
                    try { return CallPublic(observation, verb, synchronous, reply); }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(savedContext);
                        Ambient.Value = savedAmbient;
                    }
                };
                var pending = caller == Caller.Scheduler
                    ? Task.Factory.StartNew(invoke, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler).Unwrap()
                    : Task.Run(invoke);
                // Forwarding contexts let the unfixed baseline finish instead of deadlocking a test thread.
                await pending.WaitAsync(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
                observation.Posts = context.Posts;
                observation.Queued = scheduler.Queued;
                Assert.That(transport.RequestCount, Is.EqualTo(reply == Reply.Retry ? 2 : 1));
                Assert.That(transport.Method.Method, Is.EqualTo(verb.ToString().ToUpperInvariant()));
                Assert.That(transport.RequestUri.Query, Does.Not.Contain("api_key"));
                Assert.That(observation.AmbientBefore, Is.EqualTo("synthetic-write"));
                Assert.That(observation.AmbientAfter, Is.EqualTo("synthetic-write"));
                var expectedPath = reply == Reply.Accepted ? R4MEInfrastructureSettingsV5.VehicleBulkRestore
                    : verb == HttpMethodType.Post ? R4MEInfrastructureSettingsV5.LocationsList
                    : verb == HttpMethodType.Put ? R4MEInfrastructureSettingsV5.RouteSchedules + "/synthetic-route"
                    : R4MEInfrastructureSettingsV5.Vehicles + "/" + VehicleId;
                Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(expectedPath));
                observation.Path = transport.RequestUri.PathAndQuery;
                if (exchange.Responses.Count > 0)
                    observation.FinalDisposals = exchange.Responses[exchange.Responses.Count - 1].DisposeCalls;
                if (reply == Reply.Rejected || reply == Reply.Malformed || reply == Reply.TransportFailure || reply == Reply.Canceled || reply == Reply.Timeout)
                {
                    Assert.That(observation.ResultJson, Is.Null);
                    Assert.That(observation.Error?.Status, Is.False);
                    Assert.That(observation.Error.Messages, Is.Not.Empty);
                }
                else
                {
                    Assert.That(observation.Error, Is.Null);
                    Assert.That(observation.ResultJson, Is.Not.Empty);
                    if (reply == Reply.Success || reply == Reply.Immediate || reply == Reply.BodyYield || reply == Reply.Retry)
                        Assert.That(observation.ResultJson, Does.Contain(verb == HttpMethodType.Post ? "42" : verb == HttpMethodType.Put ? "synthetic-schedule" : VehicleId));
                }
                return observation;
            }
        }

        private static async Task CallPublic(Observation observation, HttpMethodType verb, bool synchronous, Reply reply)
        {
            object value;
            ResultResponse error;
            var manager = new VehicleManagerV5(string.Empty);
            if (reply == Reply.Accepted)
            {
                var ids = new[] { VehicleId };
                if (synchronous) value = manager.RestoreVehicles(ids, out error);
                else
                {
                    var response = await manager.RestoreVehiclesAsync(ids).ConfigureAwait(false);
                    value = response.Item1;
                    error = response.Item2;
                    observation.Job = response.Item3;
                }
                Assert.That(ids, Is.EqualTo(new[] { VehicleId }));
                var status = (StatusResponse)value;
                Assert.That(status.Status, Is.True);
                Assert.That(status.StatusCode, Is.EqualTo(202));
            }
            else if (reply == Reply.Raw)
            {
                value = manager.GetStringResponseFromAPI(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, verb, out error);
                Assert.That(value, Is.EqualTo("raw response — café"));
            }
            else if (reply == Reply.Supplied)
            {
                using (var content = new StringContent("{\"fixture\":true}"))
                {
                    value = manager.GetJsonObjectFromAPI<StatusResponse>(new GenericParameters(), R4MEInfrastructureSettingsV5.LocationsList, verb, content, out error);
                    Assert.That(await content.ReadAsStringAsync().ConfigureAwait(false), Is.EqualTo("{\"fixture\":true}"));
                    Assert.That(((StatusResponse)value).Status, Is.True);
                }
            }
            else if (verb == HttpMethodType.Post)
            {
                var locations = new LocationManagerV5(string.Empty);
                var input = new LocationCombinedRequest();
                if (synchronous) value = locations.GetLocationsList(input, out error);
                else
                {
                    var response = await locations.GetLocationsListAsync(input).ConfigureAwait(false);
                    value = response.Item1;
                    error = response.Item2;
                }
            }
            else if (verb == HttpMethodType.Put)
            {
                var schedules = new SchedulesManagerV5(string.Empty);
                var input = new RouteSchedule
                {
                    RouteId = "synthetic-route",
                    ScheduleUid = "synthetic-schedule"
                };
                if (synchronous) value = schedules.UpdateRouteSchedule("synthetic-route", input, out error);
                else
                {
                    var response = await schedules.UpdateRouteScheduleAsync("synthetic-route", input).ConfigureAwait(false);
                    value = response.Item1;
                    error = response.Item2;
                }
                Assert.That(input.RouteId, Is.EqualTo("synthetic-route"));
                Assert.That(input.ScheduleUid, Is.EqualTo("synthetic-schedule"));
            }
            else if (verb == HttpMethodType.Delete)
            {
                if (synchronous) value = manager.DeleteVehicle(VehicleId, out error);
                else
                {
                    var response = await manager.DeleteVehicleAsync(VehicleId).ConfigureAwait(false);
                    value = response.Item1;
                    error = response.Item2;
                }
            }
            else
            {
                var input = new Vehicle { VehicleId = VehicleId };
                if (synchronous) value = manager.UpdateVehicle(input, out error);
                else
                {
                    var response = await manager.UpdateVehicleAsync(input).ConfigureAwait(false);
                    value = response.Item1;
                    error = response.Item2;
                }
                Assert.That(input.VehicleId, Is.EqualTo(VehicleId));
            }
            observation.ResultJson = value == null ? null : R4MeUtils.SerializeObjectToJson(value, true);
            observation.Error = error;
        }

        private static void AssertEquivalent(Observation actual, Observation control)
        {
            Assert.That(actual.ResultJson, Is.EqualTo(control.ResultJson));
            Assert.That(actual.Error?.Status, Is.EqualTo(control.Error?.Status));
            Assert.That(actual.Error?.Code, Is.EqualTo(control.Error?.Code));
            Assert.That(actual.Error?.ExitCode, Is.EqualTo(control.Error?.ExitCode));
            Assert.That(actual.Error?.Messages, Is.EqualTo(control.Error?.Messages));
            Assert.That(actual.Body, Is.EqualTo(control.Body));
            Assert.That(actual.Path, Is.EqualTo(control.Path));
            // Preserve baseline ownership without requiring a leak after #373 integrates.
            Assert.That(actual.FinalDisposals, Is.EqualTo(control.FinalDisposals));
        }

        private sealed class Observation
        {
            public string ResultJson, Body, Path, Job, AmbientBefore, AmbientAfter;
            public ResultResponse Error;
            public int CallerThread, HandlerThread, Posts, Queued, FinalDisposals, Retries, RetryAttempt, RetryThread, BodySerializations;
            public SynchronizationContext HandlerContext, RetryContext, ContentContext;
            public TaskScheduler HandlerScheduler;
            public Exception RetryException;
        }

        private sealed class Exchange : IDisposable
        {
            private readonly Observation _observation;
            private readonly HttpMethodType _verb;
            private readonly Reply _reply;
            public readonly List<OwnedResponse> Responses = new List<OwnedResponse>();
            public Exchange(Observation observation, HttpMethodType verb, Reply reply)
            {
                _observation = observation;
                _verb = verb;
                _reply = reply;
            }

            public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                _observation.HandlerThread = Thread.CurrentThread.ManagedThreadId;
                _observation.HandlerContext = SynchronizationContext.Current;
                _observation.HandlerScheduler = TaskScheduler.Current;
                _observation.AmbientBefore = Ambient.Value;
                if (_reply != Reply.Immediate && _reply != Reply.BodyYield) await Task.Yield();
                _observation.AmbientAfter = Ambient.Value;
                _observation.Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (_reply == Reply.TransportFailure) throw new HttpRequestException("synthetic write failure");
                if (_reply == Reply.Canceled) throw new TaskCanceledException("synthetic cancellation");
                if (_reply == Reply.Timeout) await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
                var status = _reply == Reply.Rejected ? HttpStatusCode.BadRequest
                    : _reply == Reply.Accepted ? HttpStatusCode.Accepted
                    : _reply == Reply.Retry && Responses.Count == 0 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK;
                var body = _reply == Reply.Malformed ? "{"
                    : _reply == Reply.Rejected ? "synthetic rejection"
                    : _reply == Reply.Raw ? "raw response — café"
                    : _reply == Reply.Supplied || _reply == Reply.Accepted ? "{\"status\":true}"
                    : _verb == HttpMethodType.Post ? "{\"items\":[{\"address_id\":42}],\"total_items_count\":1}"
                    : _verb == HttpMethodType.Put ? "{\"data\":[{\"route_id\":\"synthetic-route\",\"schedule_uid\":\"synthetic-schedule\"}]}"
                    : "{\"vehicle_id\":\"" + VehicleId + "\"}";
                HttpContent content = _reply == Reply.Accepted ? new HttpConnectionResponseContent(body)
                    : _reply == Reply.Rejected ? new StringContent(body)
                    : _reply == Reply.BodyYield ? new YieldingContent(body, _observation)
                    : new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(body)));
                var response = new OwnedResponse(status)
                {
                    Content = content,
                    RequestMessage = request
                };
                if (_reply == Reply.Accepted) response.Headers.Location = new Uri("https://jobs.invalid/jobs/" + JobId);
                Responses.Add(response);
                return response;
            }

            public void Dispose()
            {
                foreach (var response in Responses)
                    if (response.DisposeCalls == 0) response.Dispose();
            }
        }

        private sealed class YieldingContent : StreamContent
        {
            private readonly Observation _observation;
            public YieldingContent(string body, Observation observation) : base(new MemoryStream(Encoding.UTF8.GetBytes(body))) { _observation = observation; }
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => Serialize(stream, context);
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context, CancellationToken cancellationToken) => Serialize(stream, context);
            private async Task Serialize(Stream stream, TransportContext context)
            {
                _observation.BodySerializations++;
                _observation.ContentContext = SynchronizationContext.Current;
                await Task.Yield();
                await base.SerializeToStreamAsync(stream, context).ConfigureAwait(false);
            }
        }

        private sealed class HttpConnectionResponseContent : StringContent
        {
            public HttpConnectionResponseContent(string body) : base(body) { }
        }

        private sealed class OwnedResponse : HttpResponseMessage
        {
            public OwnedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }

        private sealed class RecordingContext : SynchronizationContext
        {
            private int _posts;
            public int Posts => Volatile.Read(ref _posts);
            public override void Post(SendOrPostCallback callback, object state)
            {
                Interlocked.Increment(ref _posts);
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }
        }

        private sealed class RecordingScheduler : TaskScheduler
        {
            private int _queued;
            public int Queued => Volatile.Read(ref _queued);
            protected override void QueueTask(Task task)
            {
                Interlocked.Increment(ref _queued);
                ThreadPool.QueueUserWorkItem(_ => TryExecuteTask(task));
            }
            protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;
            protected override IEnumerable<Task> GetScheduledTasks() => Array.Empty<Task>();
        }
    }
}