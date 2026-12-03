using System;
using System.Net;
using System.Net.Http;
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
    public class PostRequestTimeoutTests
    {
        [Test]
        [Explicit("Exercises the SDK's five-minute POST timeout with an in-memory handler.")]
        public void SynchronousPostCancelsAnOutstandingRequest()
        {
            var previousTimeout = Route4MeConfig.HttpTimeout;
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            var handler = new PendingPostHandler();
            try
            {
                Route4MeConfig.HttpTimeout = TimeSpan.FromMinutes(10);
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                var manager = new Route4MeManager("unused");
                var url = $"https://{Guid.NewGuid():N}.invalid/request";

                manager.GetJsonObjectFromAPI<string>(new GenericParameters(), url, HttpMethodType.Post, out _);

                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.Cancelled, Is.True);
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                Route4MeConfig.HttpTimeout = previousTimeout;
            }
        }

        private sealed class PendingPostHandler : HttpMessageHandler
        {
            public HttpMethod Method { get; private set; }
            public bool Cancelled { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(6), cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    Cancelled = true;
                    throw;
                }

                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
        }
    }
}
