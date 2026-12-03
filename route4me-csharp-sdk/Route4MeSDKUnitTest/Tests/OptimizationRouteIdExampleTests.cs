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
    public class OptimizationRouteIdExampleTests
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

        [TestCase(false)]
        [TestCase(true)]
        public void ExplicitCommandReadsFirstRouteId(bool useAsync)
        {
            const string optimizationId = "fixture optimization&A=2+3#4";
            Assert.That(OptimizationRouteIdExample.Run(Arguments(useAsync, optimizationId)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.ApiHost));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["optimization_problem_id"], Is.EqualTo(optimizationId));
            Assert.That(query["wait_for_final_state"], Is.EqualTo("1"));
            Assert.That(query["api_key"], Is.EqualTo("unused"));
            Assert.That(query.Count, Is.EqualTo(3));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_output.ToString(), Is.EqualTo("first-route" + Environment.NewLine));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyRoutesReturnNoRouteId(bool useAsync)
        {
            _handler.Json = "{\"routes\":[]}";
            AssertNoRouteId(useAsync);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingRoutesReturnNoRouteId(bool useAsync)
        {
            _handler.Json = "{}";
            AssertNoRouteId(useAsync);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedRequestDoesNotPrintDiagnostics(bool useAsync)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "{\"errors\":[\"diagnostic unused\"]}";
            AssertFailure(useAsync);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InvalidResponseDoesNotPrintDiagnostics(bool useAsync)
        {
            _handler.Json = "<diagnostic>unused</diagnostic>";
            AssertFailure(useAsync);
        }

        [Test]
        public void HelpDoesNotRequireCredentialsOrSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OptimizationRouteIdExample.Run(new[] { "route-id", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/api.v4/optimization_problem.php"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var cases = new[]
            {
                new[] { "route-id" },
                new[] { "route-id", " " },
                new[] { "route-id", "fixture-optimization", "--unknown" },
                new[] { "route-id", "fixture-optimization", "--async", "extra" },
                new[] { "route-id", "--async" },
                new[] { "route-id", "--help", "--async" }
            };
            Assert.That(OptimizationRouteIdExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(OptimizationRouteIdExample.Run(Arguments(false)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private void AssertNoRouteId(bool useAsync)
        {
            Assert.That(OptimizationRouteIdExample.Run(Arguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("No route ID was returned for this optimization."));
        }

        private void AssertFailure(bool useAsync)
        {
            Assert.That(OptimizationRouteIdExample.Run(Arguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Unable to read a route ID from the optimization."));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("diagnostic"));
            Assert.That(_output.ToString(), Does.Not.Contain("api_key="));
        }

        private static string[] Arguments(bool useAsync, string optimizationId = "fixture-optimization")
        {
            return useAsync
                ? new[] { "route-id", optimizationId, "--async" }
                : new[] { "route-id", optimizationId };
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Json { get; set; } = "{\"routes\":[{\"route_id\":\"first-route\"},{\"route_id\":\"second-route\"}]}";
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
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}