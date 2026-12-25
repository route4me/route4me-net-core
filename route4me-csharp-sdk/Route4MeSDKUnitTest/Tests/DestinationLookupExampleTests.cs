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
    public class DestinationLookupExampleTests
    {
        private const string Label = "private-label &+/%? #";
        private const string Order = "private-order";
        private const string LabelBody = "{\"destination_id\":1234567,\"destination_uuid\":\"private-destination\",\"route_id\":\"private-route\",\"destination_address\":\"Private Street\",\"assigned_user_driver\":\"Private Driver\",\"tracking_number\":\"private-tracking\"}";
        private const string OrderBody = "{\"items\":[{\"route_destination_id\":1234567,\"destination_name\":\"Private Name\",\"customer_id\":\"private-customer\"},{\"route_destination_id\":7654321}]}";
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteDestinations).GetLeftPart(UriPartial.Authority);
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReadsLabelWithoutPrivateOutput(bool asynchronous)
        {
            _handler.Json = LabelBody;
            Assert.That(DestinationLookupExample.Run(Arguments(false, asynchronous)), Is.Zero);
            AssertRequest("/sorting");
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["label_code"], Is.EqualTo(Label));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(_output.ToString(), Does.Contain("Destination identifier returned: yes"));
            Assert.That(_output.ToString(), Does.Contain("Route identifier returned: yes"));
            AssertPrivateValuesAbsent();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReadsOrderWithoutPrivateOutput(bool asynchronous)
        {
            _handler.Json = OrderBody;
            Assert.That(DestinationLookupExample.Run(Arguments(true, asynchronous)), Is.Zero);
            AssertRequest("/order/" + Order);
            AssertNoQueryFields();
            Assert.That(_output.ToString(), Does.Contain("Destinations returned: 2"));
            Assert.That(_output.ToString(), Does.Contain("Destination identifiers returned: 2"));
            AssertPrivateValuesAbsent();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EmptyOrderResultsHaveZeroCounts(bool asynchronous)
        {
            _handler.Json = "{\"items\":[]}";
            Assert.That(DestinationLookupExample.Run(Arguments(true, asynchronous)), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Destinations returned: 0"));
            Assert.That(_output.ToString(), Does.Contain("Destination identifiers returned: 0"));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void MissingOrderItemsAreNotReportedAsZero(int shape, bool asynchronous)
        {
            _handler.Json = new[] { "{}", "{\"items\":null}", "{\"items\":[null]}" }[shape];
            Assert.That(DestinationLookupExample.Run(Arguments(true, asynchronous)), Is.EqualTo(1));
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Not.Contain("Destinations returned:"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingLabelFieldsAreReportedAsAbsent(bool asynchronous)
        {
            _handler.Json = "{}";
            Assert.That(DestinationLookupExample.Run(Arguments(false, asynchronous)), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("Destination identifier returned: no"));
            Assert.That(_output.ToString(), Does.Contain("Route identifier returned: no"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void HttpFailureDoesNotPrintPrivateResponse(int mode)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Json = mode < 2 ? LabelBody : OrderBody;
            AssertFailure(mode);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void MalformedResponseUsesGenericFailure(int mode)
        {
            _handler.Json = "{private-token";
            AssertFailure(mode);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void NullResponseUsesGenericFailure(int mode)
        {
            _handler.Json = "null";
            AssertFailure(mode);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RawOrderIdentifierIsEncodedOnce(bool asynchronous)
        {
            const string raw = "order.v1 /?#+%東京";
            _handler.Json = OrderBody;
            var args = Arguments(true, asynchronous);
            args[2] = raw;
            Assert.That(DestinationLookupExample.Run(args), Is.Zero);
            AssertRequest("/order/" + Uri.EscapeDataString(raw));
            AssertNoQueryFields();
            Assert.That(_output.ToString(), Does.Not.Contain(raw));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void InvalidArgumentsSendNoRequests(int scenario)
        {
            string[][] inputs =
            {
                Array.Empty<string>(),
                new[] { "wrong", "label", "id" },
                new[] { "destination-lookup", "delete", "id" },
                new[] { "destination-lookup", "label", " " },
                new[] { "destination-lookup", "order", "." },
                new[] { "destination-lookup", "order", ".." },
                new[] { "destination-lookup", "order", "--async" },
                new[] { "destination-lookup", "label", "--help" },
                new[] { "destination-lookup", "order", "id", "--wrong" },
                new[] { "destination-lookup", "label", "id", "--async", "extra" }
            };
            Assert.That(DestinationLookupExample.Run(inputs[scenario]), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingCredentialsSendNoRequest(bool order)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(DestinationLookupExample.Run(Arguments(order, false)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public void HelpNeedsNoKeyAndSendsNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(DestinationLookupExample.Run(new[] { "destination-lookup", "--help" }), Is.Zero);
            Assert.That(_output.ToString(), Does.Contain("label <label-code>"));
            Assert.That(_output.ToString(), Does.Contain("order <raw-order-uuid>"));
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(bool order, bool asynchronous)
        {
            return asynchronous
                ? new[] { "destination-lookup", order ? "order" : "label", order ? Order : Label, "--async" }
                : new[] { "destination-lookup", order ? "order" : "label", order ? Order : Label };
        }

        private void AssertRequest(string suffix)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.RouteDestinations + suffix));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
        }

        private void AssertNoQueryFields()
        {
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(Array.FindAll(query.AllKeys, key => !string.IsNullOrEmpty(key)), Is.Empty);
        }

        private void AssertFailure(int mode)
        {
            Assert.That(DestinationLookupExample.Run(Arguments(mode >= 2, mode % 2 == 1)), Is.EqualTo(1));
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_output.ToString(), Does.Contain("did not return a usable response"));
            AssertPrivateValuesAbsent();
        }

        private void AssertPrivateValuesAbsent()
        {
            foreach (string value in new[] { "unused", "private-", "Private ", "1234567", "7654321", "route4me.com" })
                Assert.That(_output.ToString(), Does.Not.Contain(value));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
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