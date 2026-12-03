using System;
using System.Collections;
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

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderUpdatesExampleTests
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

        [TestCase(false, "0", TestName = "SyncPreservesExplicitZeroTimestamp")]
        [TestCase(true, "0", TestName = "AsyncPreservesExplicitZeroTimestamp")]
        [TestCase(false, "4102444800", TestName = "SyncPreservesTimestampBeyond2038")]
        [TestCase(true, "4102444800", TestName = "AsyncPreservesTimestampBeyond2038")]
        public void ReadsUpdatesWithExplicitTimestamp(bool useAsync, string timestamp)
        {
            Assert.That(OrderUpdatesExample.Run(Arguments(useAsync, timestamp)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.GetOrdersUpdate));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/api.v4/orders/changes.php"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["last_known_ts"], Is.EqualTo(timestamp));
            Assert.That(query.GetValues("last_known_ts"), Has.Length.EqualTo(1));
            Assert.That(query["api_key"], Is.EqualTo("unused"));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_output.ToString(), Does.Contain("Received 2 order updates."));
            Assert.That(_output.ToString(), Does.Contain("Order 701: updated 4102444801"));
            Assert.That(_output.ToString(), Does.Contain("Order 702: updated 4102444802"));
            Assert.That(_output.ToString(), Does.Not.Contain("fixture-private-note"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyUpdatesAreSuccessful(bool useAsync)
        {
            _handler.Body = "{\"data\":[]}";
            Assert.That(OrderUpdatesExample.Run(Arguments(useAsync)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Received 0 order updates."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HttpFailurePrintsNoRequestDiagnostics(bool useAsync)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Body = "{\"errors\":[\"diagnostic unused\"]}";
            Assert.That(OrderUpdatesExample.Run(Arguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Unable to read order updates."));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("diagnostic"));
            Assert.That(_output.ToString(), Does.Not.Contain("api_key="));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingDataIsAnUnusableResponse(bool useAsync)
        {
            _handler.Body = "{}";
            Assert.That(OrderUpdatesExample.Run(Arguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Unable to read order updates."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MalformedResponseUsesGenericFailure(bool useAsync)
        {
            _handler.Body = "{";
            Assert.That(OrderUpdatesExample.Run(Arguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to read order updates."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var cases = new[]
            {
                new[] { "order-updates" },
                new[] { "order-updates", "--async" },
                new[] { "order-updates", "not-a-number" },
                new[] { "order-updates", "-1" },
                new[] { "order-updates", "1.5" },
                new[] { "order-updates", "9223372036854775808" },
                new[] { "order-updates", "10", "--other" },
                new[] { "order-updates", "10", "--async", "extra" }
            };
            Assert.That(OrderUpdatesExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Usage: order-updates"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [Test]
        public void HelpDoesNotRequireCredentialsOrSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OrderUpdatesExample.Run(new[] { "order-updates", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/api.v4/orders/changes.php"));
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OrderUpdatesExample.Run(Arguments(false)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Set ROUTE4ME_API_KEY"));
        }

        private static string[] Arguments(bool useAsync, string timestamp = "4102444800")
        {
            return useAsync ? new[] { "order-updates", timestamp, "--async" } : new[] { "order-updates", timestamp };
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = "{\"data\":[{\"order_id\":701,\"updated_timestamp\":\"4102444801\",\"EXT_FIELD_custom_data\":{\"note\":\"fixture-private-note\"}},{\"order_id\":702,\"updated_timestamp\":\"4102444802\"}]}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Body)))
                });
            }
        }
    }
}