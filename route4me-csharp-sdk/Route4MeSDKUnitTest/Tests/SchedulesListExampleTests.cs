using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class SchedulesListExampleTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.Schedules).GetLeftPart(UriPartial.Authority);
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
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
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
        public void ListsScheduleDefinitionsOnly(bool asynchronous)
        {
            Assert.That(SchedulesListExample.Run(Arguments(asynchronous)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/recurring-routes/schedules"));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.Schedules));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_output.ToString(), Does.Contain("Received 2 schedules."));
            Assert.That(_output.ToString(), Does.Contain("Schedule fixture-1: Weekday"));
            Assert.That(_output.ToString(), Does.Contain("Schedule fixture-2: Weekend"));
            Assert.That(_output.ToString(), Does.Not.Contain("fixture-private-detail"));
            Assert.That(_output.ToString(), Does.Not.Contain("unused"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyCollectionIsSuccessful(bool asynchronous)
        {
            _handler.Body = "{\"data\":[]}";
            Assert.That(SchedulesListExample.Run(Arguments(asynchronous)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Received 0 schedules."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void UnusableCollectionReturnsFailure(int scenario)
        {
            var bodies = new[] { "{}", "null", "{\"data\":null}", "{\"data\":{}}" };
            _handler.Body = bodies[scenario / 2];
            Assert.That(SchedulesListExample.Run(Arguments(scenario % 2 == 1)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to list schedules."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MalformedJsonReturnsGenericFailure(bool asynchronous)
        {
            _handler.Body = "{";
            Assert.That(SchedulesListExample.Run(Arguments(asynchronous)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to list schedules."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HttpFailureDoesNotPrintResponseOrCredentials(bool asynchronous)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Body = "{\"data\":[{\"schedule_uid\":\"fixture-1\",\"name\":\"diagnostic unused\"}]}";
            Assert.That(SchedulesListExample.Run(Arguments(asynchronous)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to list schedules."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NullCollectionEntriesAreSkipped(bool asynchronous)
        {
            _handler.Body = "{\"data\":[null,{\"schedule_uid\":\"fixture-1\",\"name\":\"Weekday\"}]}";
            Assert.That(SchedulesListExample.Run(Arguments(asynchronous)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("Schedule fixture-1: Weekday"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void InvalidArgumentsSendNoRequests(int scenario)
        {
            var cases = new[]
            {
                Array.Empty<string>(),
                new[] { "schedules" },
                new[] { "schedules", "delete", "fixture-id" },
                new[] { "schedules", "copy-status", "fixture-route" },
                new[] { "schedules", "list", "--other" },
                new[] { "schedules", "list", "--async", "extra" },
                new[] { "schedules", "--async" }
            };
            Assert.That(SchedulesListExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Usage: schedules list"));
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(SchedulesListExample.Run(new[] { "schedules", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void MissingKeySendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(SchedulesListExample.Run(Arguments(false)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Set ROUTE4ME_API_KEY"));
        }

        private static string[] Arguments(bool asynchronous)
        {
            return asynchronous ? new[] { "schedules", "list", "--async" } : new[] { "schedules", "list" };
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = "{\"data\":[{\"schedule_uid\":\"fixture-1\",\"name\":\"Weekday\",\"timezone\":\"UTC\",\"schedule\":[{\"description\":\"fixture-private-detail\"}]},{\"schedule_uid\":\"fixture-2\",\"name\":\"Weekend\"}]}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasContent { get; private set; }
            public string Authorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasContent = request.Content != null;
                Authorization = request.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Body)))
                });
            }
        }
    }
}