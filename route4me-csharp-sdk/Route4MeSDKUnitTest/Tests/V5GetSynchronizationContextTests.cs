using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Polly;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.Schedules;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V5GetSynchronizationContextTests
    {
        private const string AmbientValue = "synthetic-v5-get-context";
        private const string ScheduleId = "synthetic-schedule";
        private static readonly AsyncLocal<string> Ambient = new AsyncLocal<string>();
        private int _previousRetries;
        private TimeSpan _previousDelay;
        private bool _previousCircuitBreaker;
        private Action<Exception, TimeSpan, int, Context> _previousOnRetry;

        public enum Reply
        {
            Success,
            Immediate,
            Rejected,
            Malformed,
            TransportFailure,
            Canceled,
            Retry
        }

        private enum Caller
        {
            ContextFree,
            Context,
            Scheduler
        }

        [SetUp]
        public void SaveConfiguration()
        {
            _previousRetries = Route4MeConfig.RetryCount;
            _previousDelay = Route4MeConfig.RetryInitialDelay;
            _previousCircuitBreaker = Route4MeConfig.EnableCircuitBreaker;
            _previousOnRetry = Route4MeConfig.OnRetry;
            Route4MeConfig.RetryInitialDelay = TimeSpan.Zero;
            Route4MeConfig.EnableCircuitBreaker = false;
        }

        [TearDown]
        public void RestoreConfiguration()
        {
            Route4MeConfig.RetryCount = _previousRetries;
            Route4MeConfig.RetryInitialDelay = _previousDelay;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuitBreaker;
            Route4MeConfig.OnRetry = _previousOnRetry;
        }

        [Test]
        public async Task SynchronousGetDoesNotPostToCallerContext()
        {
            var actual = await Observe(true, Caller.Context, Reply.Success);
            var control = await Observe(true, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.ContextPosts, Is.Zero);
            Assert.That(actual.HandlerContext, Is.Null);
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [Test]
        public async Task SynchronousGetDoesNotQueueOnCallerScheduler()
        {
            var actual = await Observe(true, Caller.Scheduler, Reply.Success);
            var control = await Observe(true, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.ScheduledTasks, Is.EqualTo(1), "Only the invocation belongs to the caller scheduler.");
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [Test]
        public async Task ContextFreeSynchronousGetStartsOnCallerThread()
        {
            var actual = await Observe(true, Caller.ContextFree, Reply.Success);
            var control = await Observe(false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.HandlerThread, Is.EqualTo(actual.CallerThread));
            Assert.That(actual.HandlerContext, Is.Null);
        }

        [Test]
        public async Task AsynchronousControlStillObservesYieldingCallerContext()
        {
            var actual = await Observe(false, Caller.Context, Reply.Success);
            var control = await Observe(false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.ContextPosts, Is.EqualTo(1));
            Assert.That(actual.HandlerContext, Is.TypeOf<RecordingContext>());
        }

        [Test]
        public async Task ImmediateCompletionKeepsSuccessfulResult()
        {
            var actual = await Observe(true, Caller.Context, Reply.Immediate);
            var control = await Observe(true, Caller.ContextFree, Reply.Immediate);
            AssertEquivalent(actual, control);
            Assert.That(actual.ContextPosts, Is.Zero);
        }

        [TestCase(Reply.Rejected)]
        [TestCase(Reply.Malformed)]
        [TestCase(Reply.TransportFailure)]
        [TestCase(Reply.Canceled)]
        public async Task SynchronousFailureKeepsExistingErrorMapping(Reply reply)
        {
            var actual = await Observe(true, Caller.Context, reply);
            var control = await Observe(true, Caller.ContextFree, reply);
            AssertEquivalent(actual, control);
            Assert.That(actual.Result, Is.Null);
            Assert.That(actual.Error, Is.Not.Null);
            Assert.That(actual.Error.Status, Is.False);
            Assert.That(actual.Error.Messages, Is.Not.Empty);
            Assert.That(actual.ContextPosts, Is.Zero);
        }

        [Test]
        public async Task RetryKeepsCallbackOnCallerContextAndFinalResponseOwnership()
        {
            var actual = await Observe(true, Caller.Context, Reply.Retry);
            var control = await Observe(true, Caller.ContextFree, Reply.Retry);
            AssertEquivalent(actual, control);
            Assert.That(actual.RetryCount, Is.EqualTo(1));
            Assert.That(actual.RetryAttempt, Is.EqualTo(1));
            Assert.That(actual.RetryException, Is.Null);
            Assert.That(actual.RetryContext, Is.TypeOf<RecordingContext>());
            Assert.That(actual.RetryThread, Is.EqualTo(actual.CallerThread));
            Assert.That(actual.ContextPosts, Is.Zero);
        }

        private static async Task<Observation> Observe(bool synchronous, Caller caller, Reply reply)
        {
            var context = new RecordingContext();
            var scheduler = new RecordingScheduler();
            var observation = new Observation();
            Route4MeConfig.RetryCount = reply == Reply.Retry ? 1 : 0;
            Route4MeConfig.OnRetry = (exception, delay, attempt, policyContext) =>
            {
                observation.RetryCount++;
                observation.RetryAttempt = attempt;
                observation.RetryException = exception;
                observation.RetryContext = SynchronizationContext.Current;
                observation.RetryThread = Thread.CurrentThread.ManagedThreadId;
            };
            using (var exchange = new Exchange(observation, reply))
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettingsV5.Schedules, exchange.SendAsync))
            {
                Func<Task<Observation>> invoke = () =>
                {
                    var previousContext = SynchronizationContext.Current;
                    var previousAmbient = Ambient.Value;
                    SynchronizationContext.SetSynchronizationContext(caller == Caller.Context ? context : null);
                    Ambient.Value = AmbientValue;
                    observation.CallerThread = Thread.CurrentThread.ManagedThreadId;
                    try
                    {
                        var manager = new SchedulesManagerV5(string.Empty);
                        if (!synchronous) return InvokeAsynchronous(manager, observation);
                        observation.Result = manager.GetSchedule(ScheduleId, out observation.Error);
                        return Task.FromResult(observation);
                    }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(previousContext);
                        Ambient.Value = previousAmbient;
                    }
                };
                var pending = caller == Caller.Scheduler
                    ? Task.Factory.StartNew(invoke, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler).Unwrap()
                    : Task.Run(invoke);
                // Both fake schedulers forward work to the pool, so the baseline does not deadlock.
                await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                observation.ContextPosts = context.Posts;
                observation.ScheduledTasks = scheduler.Queued;
                Assert.That(transport.RequestCount, Is.EqualTo(reply == Reply.Retry ? 2 : 1));
                Assert.That(transport.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.Schedules + "/" + ScheduleId));
                Assert.That(transport.RequestUri.Query, Does.Not.Contain("api_key"));
                Assert.That(observation.HadRequestContent, Is.False);
                Assert.That(observation.AmbientBeforeYield, Is.EqualTo(AmbientValue));
                Assert.That(observation.AmbientAfterYield, Is.EqualTo(AmbientValue));
                if (exchange.Responses.Count > 0)
                    Assert.That(exchange.Responses[exchange.Responses.Count - 1].DisposeCalls, Is.EqualTo(1), "Observe the final owner before fixture cleanup.");
                if (reply == Reply.Success || reply == Reply.Immediate || reply == Reply.Retry)
                {
                    Assert.That(observation.Error, Is.Null);
                    Assert.That(observation.Result.Data, Has.Length.EqualTo(1));
                    Assert.That(observation.Result.Data[0].ScheduleUid, Is.EqualTo(ScheduleId));
                    Assert.That(observation.Result.Data[0].Name, Is.EqualTo("Synthetic schedule"));
                }
                return observation;
            }
        }

        private static async Task<Observation> InvokeAsynchronous(SchedulesManagerV5 manager, Observation observation)
        {
            var result = await manager.GetScheduleAsync(ScheduleId).ConfigureAwait(false);
            observation.Result = result.Item1;
            observation.Error = result.Item2;
            return observation;
        }

        private static void AssertEquivalent(Observation actual, Observation control)
        {
            Assert.That(actual.Result?.Data?[0].ScheduleUid, Is.EqualTo(control.Result?.Data?[0].ScheduleUid));
            Assert.That(actual.Result?.Data?[0].Name, Is.EqualTo(control.Result?.Data?[0].Name));
            Assert.That(actual.Error?.Status, Is.EqualTo(control.Error?.Status));
            Assert.That(actual.Error?.Code, Is.EqualTo(control.Error?.Code));
            Assert.That(actual.Error?.ExitCode, Is.EqualTo(control.Error?.ExitCode));
            Assert.That(actual.Error?.Messages, Is.EqualTo(control.Error?.Messages));
        }

        private sealed class Observation
        {
            public ScheduleList Result;
            public ResultResponse Error;
            public int CallerThread;
            public int HandlerThread;
            public SynchronizationContext HandlerContext;
            public TaskScheduler HandlerScheduler;
            public string AmbientBeforeYield;
            public string AmbientAfterYield;
            public bool HadRequestContent;
            public int ContextPosts;
            public int ScheduledTasks;
            public int RetryCount;
            public int RetryAttempt;
            public Exception RetryException;
            public SynchronizationContext RetryContext;
            public int RetryThread;
        }

        private sealed class Exchange : IDisposable
        {
            private readonly Observation _observation;
            private readonly Reply _reply;
            public readonly List<OwnedResponse> Responses = new List<OwnedResponse>();

            public Exchange(Observation observation, Reply reply)
            {
                _observation = observation;
                _reply = reply;
            }

            public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                _observation.HandlerThread = Thread.CurrentThread.ManagedThreadId;
                _observation.HandlerContext = SynchronizationContext.Current;
                _observation.HandlerScheduler = TaskScheduler.Current;
                _observation.AmbientBeforeYield = Ambient.Value;
                _observation.HadRequestContent = request.Content != null;
                // Deliberately capture the supported middleware caller context/scheduler.
                if (_reply != Reply.Immediate) await Task.Yield();
                _observation.AmbientAfterYield = Ambient.Value;
                if (_reply == Reply.TransportFailure) throw new HttpRequestException("synthetic transport failure");
                if (_reply == Reply.Canceled) throw new TaskCanceledException("synthetic cancellation");
                var status = _reply == Reply.Rejected ? HttpStatusCode.BadRequest
                    : _reply == Reply.Retry && Responses.Count == 0 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK;
                var body = _reply == Reply.Malformed ? "{"
                    : "{\"data\":[{\"schedule_uid\":\"synthetic-schedule\",\"name\":\"Synthetic schedule\",\"schedule\":[]}]}";
                var response = new OwnedResponse(status)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json"),
                    RequestMessage = request
                };
                Responses.Add(response);
                return response;
            }

            public void Dispose()
            {
                foreach (var response in Responses)
                    if (response.DisposeCalls == 0) response.Dispose();
            }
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