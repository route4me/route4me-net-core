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
            AssertShortTimeout(CreateLegacyPost());
        }

        [Test]
        public void V5PostHonorsShortTimeout()
        {
            AssertShortTimeout(CreateV5Post());
        }

        [Test]
        [Explicit("Waits past the historical five-minute limit using an in-memory transport.")]
        public void LegacyPostCanExceedFiveMinutes()
        {
            AssertLongTimeout(CreateLegacyPost());
        }

        [Test]
        [Explicit("Waits past the historical five-minute limit using an in-memory transport.")]
        public void V5PostCanExceedFiveMinutes()
        {
            AssertLongTimeout(CreateV5Post());
        }

        private static void AssertShortTimeout(Func<string, HttpContent, string> post)
        {
            var handler = new DelayedPostHandler(TimeSpan.FromSeconds(15));
            const string callerBody = "{\"fixture\":\"caller-owned\"}";
            using var content = new StringContent(callerBody);
            WithTimeout(TimeSpan.FromSeconds(2), handler, origin =>
            {
                Assert.That(post(origin, null), Is.Null);
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.Cancelled, Is.True);
                Assert.That(handler.CompletedSends, Is.EqualTo(1));

                handler.ResponseBody = "\"completed\"";
                var successToken = CheckTypedPost(false, 2);
                var timedOutToken = CheckTypedPost(true, 3);
                Assert.That(successToken.IsCancellationRequested, Is.False);
                CheckTypedPost(false, 4);
                Assert.That(timedOutToken.IsCancellationRequested, Is.True);

                CancellationToken CheckTypedPost(bool shouldTimeOut, int expectedSends)
                {
                    handler.Delay = shouldTimeOut ? TimeSpan.FromSeconds(15) : TimeSpan.Zero;
                    var result = post(origin, content);
                    Assert.That(result, Is.EqualTo(shouldTimeOut ? null : "completed"));
                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                    Assert.That(handler.Cancelled, Is.EqualTo(shouldTimeOut));
                    Assert.That(handler.Token.IsCancellationRequested, Is.EqualTo(shouldTimeOut));
                    Assert.That(handler.CompletedSends, Is.EqualTo(expectedSends));
                    Assert.That(content.ReadAsStringAsync().GetAwaiter().GetResult(), Is.EqualTo(callerBody));
                    return handler.Token;
                }
            });
        }

        private static void AssertLongTimeout(Func<string, HttpContent, string> post)
        {
            var handler = new DelayedPostHandler(TimeSpan.FromSeconds(305));
            WithTimeout(TimeSpan.FromMinutes(10), handler, origin =>
            {
                var result = post(origin, null);
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.Cancelled, Is.False);
                Assert.That(result, Is.EqualTo("completed"));
            });
        }

        private static void WithTimeout(TimeSpan timeout, HttpMessageHandler handler, Action<string> scenario)
        {
            var previousTimeout = Route4MeConfig.HttpTimeout;
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            var clientsCreated = 0;
            try
            {
                Route4MeConfig.HttpTimeout = timeout;
                Route4MeConfig.HttpMessageHandlerFactory = () =>
                {
                    clientsCreated++;
                    return handler;
                };
                scenario($"https://{Guid.NewGuid():N}.invalid");
                Assert.That(clientsCreated, Is.EqualTo(1));
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                Route4MeConfig.HttpTimeout = previousTimeout;
            }
        }

        private static Func<string, HttpContent, string> CreateLegacyPost()
        {
            var manager = new Route4MeManager(string.Empty);
            var parameters = new GenericParameters();
            return (origin, content) =>
            {
                var url = origin + "/request";
                return content == null
                    ? manager.GetStringResponseFromAPI(parameters, url, HttpMethodType.Post, out _)
                    : manager.GetJsonObjectFromAPI<string>(parameters, url, HttpMethodType.Post, content, out _);
            };
        }

        private static Func<string, HttpContent, string> CreateV5Post()
        {
            var manager = new PodWorkflowManagerV5(string.Empty);
            var parameters = new GenericParameters();
            return (origin, content) =>
            {
                var url = origin + "/modules/api/v5.0/request";
                return content == null
                    ? manager.GetStringResponseFromAPI(parameters, url, HttpMethodType.Post, out _)
                    : manager.GetJsonObjectFromAPI<string>(parameters, url, HttpMethodType.Post, content, out _);
            };
        }

        private sealed class DelayedPostHandler : HttpMessageHandler
        {
            public DelayedPostHandler(TimeSpan delay)
            {
                Delay = delay;
            }

            public TimeSpan Delay { get; set; }
            public string ResponseBody { get; set; } = "completed";
            public HttpMethod Method { get; private set; }
            public bool Cancelled { get; private set; }
            public CancellationToken Token { get; private set; }
            public int CompletedSends { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                Token = cancellationToken;
                Cancelled = false;
                try
                {
                    await Task.Delay(Delay, cancellationToken).ConfigureAwait(false);
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                    };
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    Cancelled = true;
                    throw;
                }
                finally
                {
                    CompletedSends++;
                }
            }
        }
    }
}
