using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class PostRequestTimeoutTests
    {
        [Test]
        public void LegacyPostHonorsShortTimeout()
        {
            AssertShortTimeout(PostWithLegacyManager);
        }

        [Test]
        public void V5PostHonorsShortTimeout()
        {
            AssertShortTimeout(PostWithV5Manager);
        }

        [Test]
        [Explicit("Waits past the historical five-minute limit using an in-memory transport.")]
        public void LegacyPostCanExceedFiveMinutes()
        {
            AssertLongTimeout(PostWithLegacyManager);
        }

        [Test]
        [Explicit("Waits past the historical five-minute limit using an in-memory transport.")]
        public void V5PostCanExceedFiveMinutes()
        {
            AssertLongTimeout(PostWithV5Manager);
        }

        private static void AssertShortTimeout(Func<string, string> post)
        {
            var handler = new DelayedPostHandler(TimeSpan.FromSeconds(15));
            var result = SendWithTimeout(post, TimeSpan.FromSeconds(2), handler);

            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.Cancelled, Is.True);
            Assert.That(result, Is.Null);
        }

        private static void AssertLongTimeout(Func<string, string> post)
        {
            var handler = new DelayedPostHandler(TimeSpan.FromSeconds(305));
            var result = SendWithTimeout(post, TimeSpan.FromMinutes(10), handler);

            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.Cancelled, Is.False);
            Assert.That(result, Is.EqualTo("completed"));
        }

        private static string SendWithTimeout(Func<string, string> post, TimeSpan timeout, HttpMessageHandler handler)
        {
            var previousTimeout = Route4MeConfig.HttpTimeout;
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            try
            {
                Route4MeConfig.HttpTimeout = timeout;
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                return post($"https://{Guid.NewGuid():N}.invalid");
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                Route4MeConfig.HttpTimeout = previousTimeout;
            }
        }

        private static string PostWithLegacyManager(string origin)
        {
            return new Route4MeManager("unused").GetStringResponseFromAPI(new GenericParameters(),
                origin + "/request", HttpMethodType.Post, out _);
        }

        private static string PostWithV5Manager(string origin)
        {
            return new PodWorkflowManagerV5("unused").GetStringResponseFromAPI(new GenericParameters(),
                origin + "/modules/api/v5.0/request", HttpMethodType.Post, out _);
        }

        private sealed class DelayedPostHandler : HttpMessageHandler
        {
            private readonly TimeSpan _delay;

            public DelayedPostHandler(TimeSpan delay)
            {
                _delay = delay;
            }

            public HttpMethod Method { get; private set; }
            public bool Cancelled { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                try
                {
                    await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    Cancelled = true;
                    throw;
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("completed")))
                };
            }
        }
    }
}