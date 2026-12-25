using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AsyncErrorContentTests
    {
        private const string ReasonPhrase = "Upstream failure";
        private const string RequestBody = "synthetic request body";

        [Test]
        public void JsonAsyncYieldsWhileReadingRequestErrorContent()
        {
            AssertYieldsWhileReadingContent("GetJsonObjectFromAPIAsync");
        }

        [Test]
        public void XmlAsyncYieldsWhileReadingRequestErrorContent()
        {
            AssertYieldsWhileReadingContent("GetXmlObjectFromAPIAsync");
        }

        [Test]
        public Task JsonAsyncPreservesReasonWithoutRequestContent()
        {
            return AssertBodylessRequest("GetJsonObjectFromAPIAsync");
        }

        [Test]
        public Task XmlAsyncPreservesReasonWithoutRequestContent()
        {
            return AssertBodylessRequest("GetXmlObjectFromAPIAsync");
        }

        private static void AssertYieldsWhileReadingContent(string helper)
        {
            var context = new QueuedSynchronizationContext();
            var invocationReturned = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var content = new YieldingRequestContent();
            using (var handler = new MalformedErrorHandler(content))
            {
                Task<Tuple<string, string>> resultTask = null;
                Exception invocationError = null;
                var thread = new Thread(() =>
                {
                    var previousContext = SynchronizationContext.Current;
                    try
                    {
                        SynchronizationContext.SetSynchronizationContext(context);
                        resultTask = InvokeHelper(helper);
                    }
                    catch (Exception exception)
                    {
                        invocationError = exception;
                    }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(previousContext);
                        invocationReturned.TrySetResult(true);
                    }
                })
                { IsBackground = true };

                var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                var started = false;
                var joined = false;
                var callbackQueued = false;
                var returnedBeforeRelease = false;
                try
                {
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    thread.Start();
                    started = true;
                    callbackQueued = context.CallbackQueued.Wait(TimeSpan.FromSeconds(5));
                    returnedBeforeRelease = invocationReturned.Task.Wait(TimeSpan.FromSeconds(5));
                }
                finally
                {
                    // Release queued and future continuations even when the old implementation blocks.
                    // The dedicated thread is joined with a deadline so a regression cannot hang CI.
                    context.Release();
                    if (started) joined = thread.Join(TimeSpan.FromSeconds(10));
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                }

                Assert.That(joined, Is.True, "The invocation thread did not finish during cleanup.");
                Assert.That(invocationError, Is.Null);
                Assert.That(resultTask, Is.Not.Null);
                Assert.That(resultTask.Wait(TimeSpan.FromSeconds(10)), Is.True, "The async result did not finish during cleanup.");
                var result = resultTask.GetAwaiter().GetResult();

                Assert.That(callbackQueued, Is.True, "The custom content must yield to the caller's context.");
                Assert.That(content.CapturedContext, Is.SameAs(context));
                Assert.That(returnedBeforeRelease, Is.True, "An async call must return its task before its context resumes content serialization.");
                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.EqualTo(
                    $"{ReasonPhrase}; Request content: {Environment.NewLine} {RequestBody}"));
            }
        }

        private static async Task AssertBodylessRequest(string helper)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            using (var handler = new MalformedErrorHandler(null))
            {
                try
                {
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    var result = await InvokeHelper(helper);

                    Assert.That(handler.RequestCount, Is.EqualTo(1));
                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                    Assert.That(result.Item1, Is.Null);
                    Assert.That(result.Item2, Is.EqualTo(ReasonPhrase));
                }
                finally
                {
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                }
            }
        }

        private static Task<Tuple<string, string>> InvokeHelper(string helper)
        {
            var isJson = helper == "GetJsonObjectFromAPIAsync";
            var arguments = new List<object>
            {
                new GenericParameters(), $"https://{Guid.NewGuid():N}.invalid/error", HttpMethodType.Delete,
                null, false
            };
            if (isJson) arguments.Add(false);
            var method = typeof(Route4MeManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(candidate => candidate.Name == helper && candidate.IsGenericMethodDefinition &&
                    candidate.GetParameters().Length == arguments.Count)
                .MakeGenericMethod(typeof(string));
            return (Task<Tuple<string, string>>)method.Invoke(new Route4MeManager("unused"), arguments.ToArray());
        }

        private sealed class QueuedSynchronizationContext : SynchronizationContext
        {
            private readonly Queue<Tuple<SendOrPostCallback, object>> _callbacks = new Queue<Tuple<SendOrPostCallback, object>>();
            private readonly TaskCompletionSource<bool> _callbackQueued = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private bool _released;

            public Task CallbackQueued => _callbackQueued.Task;

            public override void Post(SendOrPostCallback callback, object state)
            {
                lock (_callbacks)
                {
                    if (!_released)
                    {
                        _callbacks.Enqueue(Tuple.Create(callback, state));
                        _callbackQueued.TrySetResult(true);
                        return;
                    }
                }

                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }

            public void Release()
            {
                Tuple<SendOrPostCallback, object>[] callbacks;
                lock (_callbacks)
                {
                    _released = true;
                    callbacks = _callbacks.ToArray();
                    _callbacks.Clear();
                }

                foreach (var callback in callbacks)
                    ThreadPool.QueueUserWorkItem(_ => callback.Item1(callback.Item2));
            }
        }

        private sealed class YieldingRequestContent : HttpContent
        {
            public SynchronizationContext CapturedContext { get; private set; }

            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                CapturedContext = SynchronizationContext.Current;
                await Task.Yield();
                var bytes = Encoding.UTF8.GetBytes(RequestBody);
                await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            }

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return false;
            }
        }

        private sealed class MalformedErrorHandler : HttpMessageHandler
        {
            private readonly HttpContent _requestContent;
            private HttpRequestMessage _responseRequest;
            private HttpResponseMessage _response;

            public MalformedErrorHandler(HttpContent requestContent)
            {
                _requestContent = requestContent;
            }

            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                _responseRequest = new HttpRequestMessage(HttpMethod.Delete, request.RequestUri)
                {
                    Content = _requestContent
                };
                _response = new HttpResponseMessage(HttpStatusCode.BadGateway)
                {
                    ReasonPhrase = ReasonPhrase,
                    RequestMessage = _responseRequest,
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("<malformed>")))
                };
                return Task.FromResult(_response);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _response?.Dispose();
                    _responseRequest?.Dispose();
                    _requestContent?.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}