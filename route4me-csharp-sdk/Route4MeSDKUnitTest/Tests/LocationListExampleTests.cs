using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LocationListExampleTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.LocationsList).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _lock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _lock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new CaptureHandler();
            lock (_lock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_lock)
            {
                var client = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (client != null)
                    ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [Test]
        public void ReadsOnePageOfLocations()
        {
            _handler.Response = "{\"items\":[{\"address_id\":42,\"address_alias\":\"Depot\"}],\"total_items_count\":15}";
            using var output = new StringWriter();
            Assert.That(LocationListExample.Run("fixture", output, TextWriter.Null), Is.Zero);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Path, Is.EqualTo(R4MEInfrastructureSettingsV5.LocationsList));
            var body = JObject.Parse(_handler.Body);
            Assert.That((int)body["page"], Is.EqualTo(1));
            Assert.That((int)body["per_page"], Is.EqualTo(10));
            Assert.That(output.ToString(), Does.Contain("42 Depot"));
        }

        [Test]
        public void EmptyPageShowsZeroLocations()
        {
            _handler.Response = "{\"items\":[],\"total_items_count\":0}";
            using var output = new StringWriter();
            Assert.That(LocationListExample.Run("fixture", output, TextWriter.Null), Is.Zero);
            Assert.That(output.ToString(), Does.Contain("Received 0 locations"));
        }

        [Test]
        public void RejectedRequestReturnsFailure()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            using var error = new StringWriter();
            Assert.That(LocationListExample.Run("fixture", TextWriter.Null, error), Is.EqualTo(1));
            Assert.That(error.ToString(), Does.Contain("failed").And.Not.Contain("fixture"));
        }

        [Test]
        public void MissingKeyMakesNoRequest()
        {
            Assert.That(LocationListExample.Run(null, TextWriter.Null, TextWriter.Null), Is.EqualTo(2));
            Assert.That(_handler.RequestCount, Is.Zero);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Path { get; private set; }
            public string Body { get; private set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Response { get; set; } = "{}";

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Path = request.RequestUri.GetLeftPart(UriPartial.Path);
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                return new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Response)))
                };
            }
        }
    }
}