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
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyWriteContextTests
    {
        public enum Caller
        {
            Default,
            Context,
            Scheduler
        }

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var method in new[] { HttpMethodType.Post, HttpMethodType.Put, HttpMethodType.Delete })
                foreach (var caller in new[] { Caller.Default, Caller.Context, Caller.Scheduler })
                    foreach (var rejected in new[] { false, true })
                        yield return new TestCaseData(method, caller, rejected)
                            .SetName($"{method}_{caller}_{(rejected ? "Rejected" : "Success")}");
        }

        [TestCaseSource(nameof(Cases))]
        public async Task PublicWritePreservesCallerAndResponse(HttpMethodType method, Caller caller, bool rejected)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            var ambient = new AsyncLocal<string>();
            var handler = new WriteHandler(ambient, rejected);
            using var content = new RequestContent(ambient);
            var context = new ForwardingContext();
            // The second worker lets a regressed continuation complete and report its captured scheduler.
            var schedulers = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, 2);
            var scheduler = caller == Caller.Scheduler ? schedulers.ConcurrentScheduler : TaskScheduler.Default;
            var callerThread = 0;
            var callerRestored = false;
            try
            {
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                var operation = Task.Factory.StartNew(() =>
                {
                    var previous = SynchronizationContext.Current;
                    var expected = caller == Caller.Context ? context : null;
                    SynchronizationContext.SetSynchronizationContext(expected);
                    try
                    {
                        callerThread = Thread.CurrentThread.ManagedThreadId;
                        ambient.Value = "request-scope";
                        var manager = new Route4MeManager(string.Empty);
                        var value = manager.GetJsonObjectFromAPI<AvoidanceZone>(new GenericParameters(),
                            $"https://{Guid.NewGuid():N}.invalid/write", method, content, out var error);
                        callerRestored = SynchronizationContext.Current == expected && TaskScheduler.Current == scheduler;
                        return Tuple.Create(value, error);
                    }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(previous);
                    }
                }, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler);

                Assert.That(await Task.WhenAny(operation, Task.Delay(TimeSpan.FromSeconds(15))), Is.SameAs(operation));
                var result = await operation;
                Assert.That(handler.Calls, Is.EqualTo(1));
                Assert.That(handler.Method.Method, Is.EqualTo(method.ToString().ToUpperInvariant()));
                Assert.That(handler.RequestContent, Is.SameAs(content));
                if (rejected)
                {
                    Assert.That(result.Item1, Is.Null);
                    Assert.That(result.Item2, Is.EqualTo($"fixture rejection; Request content: {Environment.NewLine} {RequestContent.Body}"));
                    content.Serializer.AssertStart(caller, callerThread);
                }
                else
                {
                    Assert.That(result.Item1.TerritoryId, Is.EqualTo("fixture-zone"));
                    Assert.That(result.Item2, Is.Empty);
                }
                handler.Transport.AssertStart(caller, callerThread);
                Assert.That(context.Posts, Is.Zero);
                Assert.That(callerRestored, Is.True);
                Assert.That(await content.ReadAsStringAsync(), Is.EqualTo(RequestContent.Body));
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                schedulers.Complete();
            }
        }

        private sealed class ForwardingContext : SynchronizationContext
        {
            public int Posts;

            public override void Post(SendOrPostCallback callback, object state)
            {
                Interlocked.Increment(ref Posts);
                ThreadPool.QueueUserWorkItem(value => callback(value), state);
            }
        }

        private sealed class StartProbe
        {
            private readonly AsyncLocal<string> _ambient;
            private int _thread;
            private SynchronizationContext _context;
            private TaskScheduler _scheduler;
            private string _afterYield;

            public StartProbe(AsyncLocal<string> ambient) => _ambient = ambient;

            public async Task Yield()
            {
                _thread = Thread.CurrentThread.ManagedThreadId;
                _context = SynchronizationContext.Current;
                _scheduler = TaskScheduler.Current;
                await Task.Yield();
                _afterYield = _ambient.Value;
            }

            public void AssertStart(Caller caller, int callerThread)
            {
                Assert.That(_afterYield, Is.EqualTo("request-scope"));
                Assert.That(_context, Is.Null);
                Assert.That(_scheduler, Is.SameAs(TaskScheduler.Default));
                if (caller == Caller.Default) Assert.That(_thread, Is.EqualTo(callerThread));
                else Assert.That(_thread, Is.Not.EqualTo(callerThread));
            }
        }

        private sealed class WriteHandler : HttpMessageHandler
        {
            private readonly bool _rejected;
            public StartProbe Transport { get; }
            public int Calls { get; private set; }
            public HttpMethod Method { get; private set; }
            public HttpContent RequestContent { get; private set; }

            public WriteHandler(AsyncLocal<string> ambient, bool rejected)
            {
                Transport = new StartProbe(ambient);
                _rejected = rejected;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Calls++;
                Method = request.Method;
                RequestContent = request.Content;
                await Transport.Yield().ConfigureAwait(false);
                // Leave request content unread so the malformed-error fallback starts its own asynchronous read.
                var json = _rejected ? "{" : "{\"territory_id\":\"fixture-zone\"}";
                return new HttpResponseMessage(_rejected ? HttpStatusCode.BadRequest : HttpStatusCode.OK)
                {
                    RequestMessage = request,
                    ReasonPhrase = _rejected ? "fixture rejection" : "OK",
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(json)))
                };
            }
        }

        private sealed class RequestContent : HttpContent
        {
            public const string Body = "fixture request";
            public StartProbe Serializer { get; }

            public RequestContent(AsyncLocal<string> ambient) => Serializer = new StartProbe(ambient);

            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                await Serializer.Yield().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(Body);
                await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            }

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return false;
            }
        }
    }
}