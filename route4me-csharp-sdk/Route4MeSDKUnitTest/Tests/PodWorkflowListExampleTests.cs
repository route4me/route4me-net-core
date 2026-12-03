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
    public class PodWorkflowListExampleTests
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
        private string _origin;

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
            _origin = new Uri(R4MEInfrastructureSettingsV5.Workflows).GetLeftPart(UriPartial.Authority);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[_origin];
                _cache.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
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
        public void ExplicitCommandListsOnePage(bool useAsync)
        {
            var args = useAsync
                ? new[] { "pod-workflows", "5", "page A&2", "--async" }
                : new[] { "pod-workflows", "5", "page A&2" };
            Assert.That(PodWorkflowListExample.Run(args), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.Workflows));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["per_page"], Is.EqualTo("5"));
            Assert.That(query["cursor"], Is.EqualTo("page A&2"));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_output.ToString(), Does.Contain("fixture-workflow: Fixture workflow"));
            Assert.That(_output.ToString(), Does.Contain("Received 1 workflows (total: 3)."));
            Assert.That(_output.ToString(), Does.Contain("Next page cursor: next-page"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DefaultCommandUsesFirstPage(bool useAsync)
        {
            Assert.That(PodWorkflowListExample.Run(DefaultArguments(useAsync)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["per_page"], Is.EqualTo("25"));
            Assert.That(query["cursor"], Is.Null);
        }

        [Test]
        public void HelpDoesNotRequireCredentialsOrSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(PodWorkflowListExample.Run(new[] { "pod-workflows", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("/modules/api/v5.0/workflows"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void InvalidArgumentsDoNotSendARequest(int scenario)
        {
            var cases = new[]
            {
                new[] { "pod-workflows", "0" },
                new[] { "pod-workflows", "-1" },
                new[] { "pod-workflows", "invalid" },
                new[] { "pod-workflows", "5", "cursor", "extra" }
            };
            Assert.That(PodWorkflowListExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingApiKeyDoesNotSendARequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(PodWorkflowListExample.Run(new[] { "pod-workflows" }), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedRequestDoesNotPrintResponseDiagnostics(bool useAsync)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = "{\"status\":false,\"messages\":{\"Error\":[\"diagnostic unused\"]}}";
            Assert.That(PodWorkflowListExample.Run(DefaultArguments(useAsync)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Unable to list POD workflows."));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
            Assert.That(_output.ToString(), Does.Not.Contain("diagnostic"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyPageIsSuccessful(bool useAsync)
        {
            _handler.Json = "{\"data\":[],\"total_items_count\":0}";
            Assert.That(PodWorkflowListExample.Run(DefaultArguments(useAsync)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Received 0 workflows (total: 0)."));
            Assert.That(_output.ToString(), Does.Not.Contain("Next page cursor:"));
        }

        private static string[] DefaultArguments(bool useAsync)
        {
            return useAsync ? new[] { "pod-workflows", "--async" } : new[] { "pod-workflows" };
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Json { get; set; } = "{\"data\":[{\"workflow_guid\":\"fixture-workflow\",\"title\":\"Fixture workflow\"}],\"total_items_count\":3,\"next_page_cursor\":\"next-page\"}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Json)))
                });
            }
        }
    }
}