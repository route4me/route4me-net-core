using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class GeocodingSynchronizationContextTests
    {
        private const string Addresses = "{\"addresses\":[{\"address\":\"Synthetic \\\"place\\\"\"}]}";
        private const string AmbientValue = "geocoding-context-control";
        private static readonly AsyncLocal<string> Ambient = new AsyncLocal<string>();

        public enum Caller
        {
            ContextFree,
            Context,
            Scheduler
        }

        public enum Reply
        {
            Success,
            Rejected,
            Malformed,
            TransportFailure
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SynchronousCallsDoNotPostToCallerContext(bool save)
        {
            var actual = await Observe(save, true, Caller.Context, Reply.Success);
            var control = await Observe(save, false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.ContextPosts, Is.Zero);
            Assert.That(actual.HandlerContext, Is.Null);
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SynchronousCallsDoNotQueueOnCallerScheduler(bool save)
        {
            var actual = await Observe(save, true, Caller.Scheduler, Reply.Success);
            var control = await Observe(save, false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.ScheduledTasks, Is.EqualTo(1), "Only the test invocation belongs to the caller scheduler.");
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ContextFreeSynchronousCallsStartOnCallerThread(bool save)
        {
            var actual = await Observe(save, true, Caller.ContextFree, Reply.Success);
            var control = await Observe(save, false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.HandlerThread, Is.EqualTo(actual.CallerThread));
            Assert.That(actual.HandlerContext, Is.Null);
            Assert.That(actual.HandlerScheduler, Is.SameAs(TaskScheduler.Default));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task AsynchronousControlsObserveYieldingCallerContext(bool save)
        {
            var actual = await Observe(save, false, Caller.Context, Reply.Success);
            var control = await Observe(save, false, Caller.ContextFree, Reply.Success);
            AssertEquivalent(actual, control);
            Assert.That(actual.HandlerContext, Is.TypeOf<RecordingContext>());
            Assert.That(actual.ContextPosts, Is.EqualTo(1));
        }

        [TestCase(false, Reply.Rejected)]
        [TestCase(true, Reply.Rejected)]
        [TestCase(false, Reply.Malformed)]
        [TestCase(true, Reply.Malformed)]
        [TestCase(false, Reply.TransportFailure)]
        [TestCase(true, Reply.TransportFailure)]
        public async Task SynchronousFailuresRetainAsynchronousResults(bool save, Reply reply)
        {
            var actual = await Observe(save, true, Caller.Context, reply);
            var control = await Observe(save, false, Caller.ContextFree, reply);
            AssertEquivalent(actual, control);
            Assert.That(actual.Error, Is.Not.Empty);
            Assert.That(actual.Upload, Is.Null);
            Assert.That(actual.Saved, Is.False);
            Assert.That(actual.ContextPosts, Is.Zero);
        }

        private static async Task<Observation> Observe(bool save, bool synchronous, Caller caller, Reply reply)
        {
            var endpoint = save ? R4MEInfrastructureSettings.SaveGeocodedAddresses : R4MEInfrastructureSettings.FastGeocoder;
            var context = new RecordingContext();
            var scheduler = new RecordingScheduler();
            var observation = new Observation();
            using (var exchange = new Exchange(observation, reply))
            using (var transport = new InMemorySdkTransport(endpoint, exchange.SendAsync))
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
                        var manager = new Route4MeManager(string.Empty);
                        return synchronous
                            ? Task.FromResult(InvokeSynchronous(manager, save, observation))
                            : InvokeAsynchronous(manager, save, observation);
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
                var completed = await Task.WhenAny(pending, Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
                Assert.That(completed, Is.SameAs(pending), "The forwarding context and scheduler must complete without a blocked UI thread.");
                await pending.ConfigureAwait(false);

                observation.ContextPosts = context.Posts;
                observation.ScheduledTasks = scheduler.Queued;
                Assert.That(transport.RequestCount, Is.EqualTo(1));
                Assert.That(transport.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
                observation.RequestUri = transport.RequestUri;
                Assert.That(observation.MediaType, Is.EqualTo("application/json"));
                Assert.That(observation.AmbientBeforeYield, Is.EqualTo(AmbientValue));
                Assert.That(observation.AmbientAfterYield, Is.EqualTo(AmbientValue));
                if (!save) Assert.That(observation.Body, Is.EqualTo(Addresses));
                if (reply == Reply.Success)
                {
                    Assert.That(observation.Error, Is.Empty);
                    if (save) Assert.That(observation.Saved, Is.True);
                    else
                    {
                        Assert.That(observation.Upload, Is.Not.Null);
                        Assert.That(observation.Upload.Status, Is.True);
                        Assert.That(observation.Upload.AddressCount, Is.EqualTo(2));
                        Assert.That(observation.Upload.OptimizationProblemId, Is.EqualTo("job-1"));
                        Assert.That(observation.Upload.TemporaryAddressesStorageId, Is.EqualTo("temp-1"));
                    }
                }
                return observation;
            }
        }

        private static Observation InvokeSynchronous(Route4MeManager manager, bool save, Observation observation)
        {
            if (save) observation.Saved = manager.SaveGeocodedAddressesToDatabase("123", out observation.Error);
            else observation.Upload = manager.UploadAddressesToTemporaryStorage(Addresses, out observation.Error);
            return observation;
        }

        private static async Task<Observation> InvokeAsynchronous(Route4MeManager manager, bool save, Observation observation)
        {
            if (save)
            {
                var result = await manager.SaveGeocodedAddressesToDatabaseAsync("123").ConfigureAwait(false);
                observation.Saved = result.Item1;
                observation.Error = result.Item2;
            }
            else
            {
                var result = await manager.UploadAddressesToTemporaryStorageAsync(Addresses).ConfigureAwait(false);
                observation.Upload = result.Item1;
                observation.Error = result.Item2;
            }
            return observation;
        }

        private static void AssertEquivalent(Observation actual, Observation control)
        {
            Assert.That(actual.Error, Is.EqualTo(control.Error));
            Assert.That(actual.Saved, Is.EqualTo(control.Saved));
            Assert.That(actual.Upload?.Status, Is.EqualTo(control.Upload?.Status));
            Assert.That(actual.Upload?.OptimizationProblemId, Is.EqualTo(control.Upload?.OptimizationProblemId));
            Assert.That(actual.Body, Is.EqualTo(control.Body), "The independent save-identifier serializer remains unchanged.");
            Assert.That(actual.RequestUri, Is.EqualTo(control.RequestUri));
        }

        private sealed class Observation
        {
            public UploadAddressesToTemporaryStorageResponse Upload;
            public bool Saved;
            public string Error;
            public string Body;
            public string MediaType;
            public Uri RequestUri;
            public int CallerThread;
            public int HandlerThread;
            public SynchronizationContext HandlerContext;
            public TaskScheduler HandlerScheduler;
            public string AmbientBeforeYield;
            public string AmbientAfterYield;
            public int ContextPosts;
            public int ScheduledTasks;
        }

        private sealed class Exchange : IDisposable
        {
            private readonly Observation _observation;
            private readonly Reply _reply;
            private HttpResponseMessage _response;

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
                _observation.MediaType = request.Content.Headers.ContentType.MediaType;
                _observation.Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                // Intentionally capture the supported handler's caller context/scheduler.
                // Both fakes forward continuations to the pool; the baseline cannot deadlock.
                await Task.Yield();
                _observation.AmbientAfterYield = Ambient.Value;
                if (_reply == Reply.TransportFailure) throw new HttpRequestException("synthetic transport failure");
                var body = _reply == Reply.Malformed ? "not-json"
                    : _reply == Reply.Rejected ? "{\"errors\":[\"synthetic rejection\"]}"
                    : "{\"status\":true,\"optimization_problem_id\":\"job-1\",\"temporary_addresses_storage_id\":\"temp-1\",\"address_count\":2}";
                _response = new HttpResponseMessage(_reply == Reply.Rejected ? HttpStatusCode.BadRequest : HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(body))),
                    RequestMessage = request
                };
                return _response;
            }

            public void Dispose() => _response?.Dispose();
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