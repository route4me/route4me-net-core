using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyDistanceTests
    {
        private const string ApiKey = "key+&";
        private readonly RecordingHandler handler = new RecordingHandler();
        private Func<HttpMessageHandler> previousFactory;

        [OneTimeSetUp]
        public void InstallHandler()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
        }

        [OneTimeTearDown]
        public void RestoreHandler()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
        }

        [SetUp]
        public void ResetResponse()
        {
            handler.Calls = 0;
            handler.Status = HttpStatusCode.OK;
            handler.Body = string.Empty;
            handler.Failure = null;
        }

        [TestCase(false, "0.00000000000000000001")]
        [TestCase(true, "Missing or invalid start and end address.")]
        [TestCase(true, "")]
        public async Task PreservesServiceTextAndEscapesEachInput(bool asyncCall, string body)
        {
            var manager = new Route4MeManager(ApiKey);
            const string start = "1 Québec St #4 & Main";
            const string end = "A+B / 5%";
            handler.Body = body;
            string text, error;
            if (asyncCall)
            {
                var result = await manager.CalculateDistanceAsync(start, end);
                text = result.Item1;
                error = result.Item2;
            }
            else
            {
                text = manager.CalculateDistance(start, end, out error);
            }
            Assert.That(error, Is.Empty);
            Assert.That(text, Is.EqualTo(body));
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(handler.Url, Is.EqualTo("https://api.route4me.com/api/distance.php?api_key=key%2B%26" +
                "&start=1%20Qu%C3%A9bec%20St%20%234%20%26%20Main&end=A%2BB%20%2F%205%25"));
        }

        [TestCase(null, "end", ApiKey)]
        [TestCase("start", "  ", ApiKey)]
        [TestCase("start", "end", "")]
        public void RejectsMissingInputsBeforeSending(string start, string end, string key)
        {
            Assert.That(new Route4MeManager(key).CalculateDistance(start, end, out var error), Is.Null);
            Assert.That(error, Is.Not.Empty);
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void ReportsHttpFailureWithoutExposingTheBody()
        {
            handler.Status = HttpStatusCode.BadRequest;
            handler.Body = ApiKey;
            Assert.That(new Route4MeManager(ApiKey).CalculateDistance("a", "b", out var error), Is.Null);
            Assert.That(error, Is.EqualTo("Distance request failed (HTTP 400)."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReportsTransportErrorsWithoutExposingRequestDetails(bool canceled)
        {
            if (canceled)
                handler.Failure = new TaskCanceledException(ApiKey);
            else
                handler.Failure = new HttpRequestException(ApiKey);
            var result = await new Route4MeManager(ApiKey).CalculateDistanceAsync("a", "b");
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            Assert.That(result.Item2, Does.Not.Contain(ApiKey));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public int Calls;
            public string Body;
            public HttpStatusCode Status;
            public Exception Failure;
            public string Url;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Calls++;
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.Content, Is.Null);
                Assert.That(request.Headers.Authorization, Is.Null);
                Url = request.RequestUri.AbsoluteUri;
                if (Failure != null) throw Failure;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}
