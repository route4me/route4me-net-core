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
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class SyncGetResponseStreamTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettings.MainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private StreamHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new StreamHandler();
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
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }
            _handler.Response?.Dispose();
            _handler.Dispose();
        }

        [TestCase(0, 0, TestName = "SyncTyped_0_0")]
        [TestCase(0, 1, TestName = "SyncTyped_0_1")]
        [TestCase(0, 2, TestName = "SyncTyped_0_2")]
        [TestCase(1, 0, TestName = "SyncTyped_1_0")]
        [TestCase(1, 1, TestName = "SyncTyped_1_1")]
        [TestCase(1, 2, TestName = "SyncTyped_1_2")]
        public void TypedGetClosesStreamsAfterMaterialization(int parser, int body)
        {
            SetBody(body == 0 ? SuccessBody(parser) : body == 1 ? "{" : "null");
            var result = ReadTyped(parser, out var error);
            if (body == 0)
            {
                Assert.That(parser == 0 ? ((AvoidanceZone)result).TerritoryId : ((DataObjectRoute)result).RouteId,
                    Is.EqualTo(parser == 0 ? "fixture-zone" : "fixture-route"));
                Assert.That(error, Is.Empty);
            }
            else
            {
                Assert.That(result, Is.Null);
                if (body == 1) Assert.That(error, Is.Not.Null.And.Not.Empty);
                else Assert.That(error, Is.Empty);
            }
            AssertRequest(parser);
            AssertStreamClosed();
        }

        [TestCase(0, TestName = "SyncReadFailure_0")]
        [TestCase(1, TestName = "SyncReadFailure_1")]
        public void ReadFailureClosesTheAcquiredStream(int parser)
        {
            SetBody(SuccessBody(parser));
            _handler.Stream.ThrowOnRead = true;
            var result = ReadTyped(parser, out var error);
            Assert.That(result, Is.Null);
            Assert.That(error, Does.Contain("fixture read failure"));
            AssertRequest(parser);
            AssertStreamClosed();
        }

        [TestCase(0, TestName = "SyncHttpFailure_0")]
        [TestCase(1, TestName = "SyncHttpFailure_1")]
        public void HttpErrorsKeepTheExistingAcquisitionFailure(int parser)
        {
            SetBody(SuccessBody(parser), HttpStatusCode.BadRequest);
            var result = ReadTyped(parser, out var error);
            Assert.That(result, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
            AssertRequest(parser);
            AssertStreamClosed();
        }

        [TestCase(0, TestName = "SyncSendFailure_0")]
        [TestCase(1, TestName = "SyncSendFailure_1")]
        public void SendFailureDoesNotCloseAnUnreturnedStream(int parser)
        {
            SetBody(SuccessBody(parser));
            _handler.FailSend = true;
            var result = ReadTyped(parser, out var error);
            Assert.That(result, Is.Null);
            Assert.That(error, Does.Contain("fixture send failure"));
            AssertRequest(parser);
            Assert.That(_handler.Stream.IsDisposed, Is.False);
        }

        [TestCase(0, TestName = "SyncRaw_0")]
        [TestCase(1, TestName = "SyncRaw_1")]
        public void RawGetKeepsItsExistingValueAndClosure(int body)
        {
            var text = body == 0 ? "raw fixture Ω" : string.Empty;
            SetBody(text);
            var result = new Route4MeManager(string.Empty).GetStringResponseFromAPI(new GenericParameters(),
                R4MEInfrastructureSettings.RouteHost, HttpMethodType.Get, out var error);
            Assert.That(result, Is.EqualTo(text));
            Assert.That(error, Is.Empty);
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/api.v4/route.php"));
            AssertStreamClosed();
        }

        private object ReadTyped(int parser, out string error)
        {
            var manager = new Route4MeManager(string.Empty);
            return parser == 0
                ? (object)manager.GetAvoidanceZone(new AvoidanceZoneQuery { TerritoryId = "fixture-zone" }, out error)
                : manager.GetLastLocation(new RouteParametersQuery { RouteId = "fixture-route" }, out error);
        }

        private static string SuccessBody(int parser)
        {
            return parser == 0 ? "{\"territory_id\":\"fixture-zone\"}" : "{\"route_id\":\"fixture-route\"}";
        }

        private void SetBody(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            _handler.Stream = new TrackingStream(body);
            _handler.Response = new HttpResponseMessage(status) { Content = new StreamContent(_handler.Stream) };
        }

        private void AssertRequest(int parser)
        {
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(new Uri(parser == 0 ? R4MEInfrastructureSettings.Avoidance : R4MEInfrastructureSettings.RouteHost).AbsolutePath));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query[parser == 0 ? "territory_id" : "route_id"], Is.EqualTo(parser == 0 ? "fixture-zone" : "fixture-route"));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(_handler.HasAuthorization, Is.False);
        }

        private void AssertStreamClosed()
        {
            TestContext.WriteLine("Returned stream disposed before fixture cleanup: " + _handler.Stream.IsDisposed);
            Assert.That(_handler.Stream.IsDisposed, Is.True);
        }

        private sealed class TrackingStream : MemoryStream
        {
            public TrackingStream(string content) : base(Encoding.UTF8.GetBytes(content))
            {
            }

            public bool IsDisposed { get; private set; }
            public bool ThrowOnRead { get; set; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (ThrowOnRead) throw new IOException("fixture read failure");
                return base.Read(buffer, offset, count);
            }

            public override int Read(Span<byte> buffer)
            {
                if (ThrowOnRead) throw new IOException("fixture read failure");
                return base.Read(buffer);
            }

            public override int ReadByte()
            {
                if (ThrowOnRead) throw new IOException("fixture read failure");
                return base.ReadByte();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class StreamHandler : HttpMessageHandler
        {
            public TrackingStream Stream { get; set; }
            public HttpResponseMessage Response { get; set; }
            public bool FailSend { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasAuthorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasAuthorization = request.Headers.Authorization != null;
                if (FailSend) throw new InvalidOperationException("fixture send failure");
                return Task.FromResult(Response);
            }
        }
    }
}