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
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ActivityFeedExampleTests
    {
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[R4MEInfrastructureSettings.MainHost];
                _cache.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[R4MEInfrastructureSettings.MainHost];
                _cache.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null) _cache.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [Test]
        public void ExplicitCommandReadsOnlyTheActivityFeed()
        {
            Assert.That(ActivityFeedExample.Run(new[] { "activity-feed", "5", "2" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.ActivityFeedHost));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["limit"], Is.EqualTo("5"));
            Assert.That(query["offset"], Is.EqualTo("2"));
            Assert.That(query["api_key"], Is.EqualTo("unused"));
            Assert.That(_output.ToString(), Does.Contain("fixture-activity: Fixture message"));
        }

        [Test]
        public void HelpDoesNotSendARequest()
        {
            Assert.That(ActivityFeedExample.Run(new[] { "activity-feed", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/api.v4/activity_feed.php"));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var args = scenario == 0 ? new[] { "activity-feed", "0" } : new[] { "activity-feed", "5", "-1" };
            Assert.That(ActivityFeedExample.Run(args), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(ActivityFeedExample.Run(new[] { "activity-feed" }), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void FailedRequestReturnsNonzeroWithoutPrintingCredentials()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(ActivityFeedExample.Run(new[] { "activity-feed" }), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("api_key="));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"results\":[{\"activity_id\":\"fixture-activity\",\"activity_message\":\"Fixture message\"}]}")))
                });
            }
        }
    }
}