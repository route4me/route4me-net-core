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

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AccountReadExampleTests
    {
        private readonly string[] _origins =
        {
            new Uri(R4MEInfrastructureSettings.MemberCapabilities).GetLeftPart(UriPartial.Authority),
            new Uri(R4MEInfrastructureSettingsV5.AccountProfile).GetLeftPart(UriPartial.Authority)
        };
        private string _previousApiKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private Dictionary<string, object> _previousClients;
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
            _previousClients = new Dictionary<string, object>();
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                foreach (var origin in _origins)
                {
                    _previousClients.Add(origin, _cache[origin]);
                    _cache.Remove(origin);
                }
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var origin in _origins)
                {
                    var testClient = _cache[origin];
                    _cache.Remove(origin);
                    if (_previousClients[origin] != null) _cache.Add(origin, _previousClients[origin]);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ReadsOnlySelectedResourceWithoutPrivateOutput(int scenario)
        {
            SetResponse(scenario);
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.HasContent, Is.False);
            if (scenario < 2)
            {
                Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.MemberCapabilities));
                var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
                Assert.That(query["api_key"], Is.EqualTo("unused"));
                Assert.That(query["ApiKey"], Is.EqualTo("unused"));
                Assert.That(_handler.Authorization, Is.Null);
                Assert.That(_output.ToString(), Does.Contain("Feature flags returned: 3"));
                Assert.That(_output.ToString(), Does.Contain("Enabled feature flags: 2"));
                Assert.That(_output.ToString(), Does.Contain("Travel modes returned: 2"));
                Assert.That(_output.ToString(), Does.Contain("Licensed modules returned: 2"));
            }
            else
            {
                Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/profile-api"));
                Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
                Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
                Assert.That(_output.ToString(), Does.Contain("Member identifier returned: yes"));
                Assert.That(_output.ToString(), Does.Contain("Root member identifier returned: yes"));
                Assert.That(_output.ToString(), Does.Contain("Preferred units returned: yes"));
            }
            foreach (var value in new[] { "unused", "private-feature", "private-mode", "private-module", "private-units", "private-token", "person@example.invalid", "1234567", "7654321" })
                Assert.That(_output.ToString(), Does.Not.Contain(value));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void MissingOptionalFieldsAreReportedWithoutInventedValues(int scenario)
        {
            _handler.Body = "{}";
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain(scenario < 2 ? "Feature flags returned: not returned" : "Member identifier returned: no"));
            Assert.That(_output.ToString(), Does.Contain(scenario < 2 ? "Enabled feature flags: not returned" : "Preferred units returned: no"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyCapabilityCollectionsHaveZeroCounts(bool asynchronous)
        {
            _handler.Body = "{\"features\":{},\"travelModes\":{},\"LicensedModules\":[]}";
            Assert.That(AccountReadExample.Run(Arguments(asynchronous ? 1 : 0)), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Feature flags returned: 0"));
            Assert.That(_output.ToString(), Does.Contain("Enabled feature flags: 0"));
            Assert.That(_output.ToString(), Does.Contain("Travel modes returned: 0"));
            Assert.That(_output.ToString(), Does.Contain("Licensed modules returned: 0"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void HttpFailureDoesNotPrintPrivateResponse(int scenario)
        {
            SetResponse(scenario);
            _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to read the requested account information."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void MalformedResponseUsesGenericFailure(int scenario)
        {
            _handler.Body = "{";
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to read the requested account information."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void NullResponseUsesGenericFailure(int scenario)
        {
            _handler.Body = "null";
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.EqualTo(1));
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Unable to read the requested account information."));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void InvalidArgumentsSendNoRequests(int scenario)
        {
            var cases = new[]
            {
                Array.Empty<string>(), new[] { "account-read" },
                new[] { "account-read", "preferred-unit" },
                new[] { "account-read", "profile", "--other" },
                new[] { "account-read", "capabilities", "--async", "extra" },
                new[] { "account-read", "update" }
            };
            Assert.That(AccountReadExample.Run(cases[scenario]), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(AccountReadExample.Run(new[] { "account-read", "--help" }), Is.Zero);
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(2)]
        public void MissingKeySendsNoRequest(int scenario)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(AccountReadExample.Run(Arguments(scenario)), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private static string[] Arguments(int scenario)
        {
            string operation = scenario < 2 ? "capabilities" : "profile";
            return scenario % 2 == 1 ? new[] { "account-read", operation, "--async" } : new[] { "account-read", operation };
        }

        private void SetResponse(int scenario)
        {
            _handler.Body = scenario < 2
                ? "{\"features\":{\"private-feature-a\":true,\"private-feature-b\":false,\"private-feature-c\":true},\"travelModes\":{\"private-mode-a\":\"private-mode-one\",\"private-mode-b\":\"private-mode-two\"},\"LicensedModules\":[\"private-module-a\",\"private-module-b\"]}"
                : "{\"email\":\"person@example.invalid\",\"api_key\":\"private-token\",\"member_id\":1234567,\"root_member_id\":7654321,\"preferred_units\":\"private-units\"}";
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Body { get; set; } = "{}";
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