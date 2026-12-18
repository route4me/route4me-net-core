using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using Route4MeSDKTest.Examples.Tracking;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class FormattedDeviceHistoryTests
    {
        private const string ApiKey = "offline-history-key";
        private const string RouteId = "route-one";
        private static readonly TimeSpan CheckpointTimeout = TimeSpan.FromSeconds(10);
        private static readonly byte[] Binary = { 0xEF, 0xBB, 0xBF, 0x61, 0x0D, 0x0A, 0x00, 0xFF };
        private Func<HttpMessageHandler> _previousFactory;
        private TimeSpan _previousTimeout;
        private int _previousRetries;
        private HistoryHandler _handler;
        private int _factoryCalls;

        [SetUp]
        public void SetUp()
        {
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousTimeout = Route4MeConfig.HttpTimeout;
            _previousRetries = Route4MeConfig.RetryCount;
            _handler = new HistoryHandler();
            _factoryCalls = 0;
            Route4MeConfig.HttpTimeout = TimeSpan.FromSeconds(30);
            Route4MeConfig.RetryCount = 3;
            Route4MeConfig.HttpMessageHandlerFactory = () =>
            {
                _factoryCalls++;
                return _handler;
            };
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            Route4MeConfig.HttpTimeout = _previousTimeout;
            Route4MeConfig.RetryCount = _previousRetries;
            _handler.ReleaseBody.TrySetResult(true);
            _handler.Dispose();
        }

        [TestCase("json", false, TestName = "Format_json_Sync")]
        [TestCase("json", true, TestName = "Format_json_Async")]
        [TestCase("xml", false, TestName = "Format_xml_Sync")]
        [TestCase("xml", true, TestName = "Format_xml_Async")]
        [TestCase("csv", false, TestName = "Format_csv_Sync")]
        [TestCase("csv", true, TestName = "Format_csv_Async")]
        [TestCase("txt", false, TestName = "Format_txt_Sync")]
        [TestCase("txt", true, TestName = "Format_txt_Async")]
        public async Task Format(string format, bool asynchronous)
        {
            var payloads = new Dictionary<string, string>
            {
                { "json", " {\"status\":false,\"opaque\":9007199254740993,\"date\":\"2030-01-02T03:04:05Z\"}\r\n" },
                { "xml", "<?xml version=\"1.0\"?><history><value>&amp;\u96EA</value></history>\r\n" },
                { "csv", "first,second\r\n\"a,b\",\"\u96EA\"\r\n" },
                { "txt", "unstructured \u96EA history\r\n  untouched\t\n" }
            };
            _handler.Payload = Encoding.UTF8.GetBytes(payloads[format]);
            const string routeId = "route /+?&#%2F\u96EA";
            var parameters = new GPSParameters
            {
                RouteId = routeId,
                Format = format,
                TimePeriod = "custom",
                StartDate = 0,
                EndDate = 4102444800L,
                LastPosition = false,
                MemberId = 42
            };
            parameters.ParametersCollection.Add("route_id", "ignored-route");
            parameters.ParametersCollection.Add("api_key", "ignored-synthetic-key");
            parameters.ParametersCollection.Add("extra", "untouched");
            var collection = parameters.ParametersCollection;
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                using (var manager = new FormattedDeviceHistoryManager(ApiKey))
                {
                    var result = await Read(manager, parameters, asynchronous).ConfigureAwait(false);
                    AssertSuccess(result, _handler.Payload);
                    AssertQuery(0, routeId, "route_id", "format", "time_period", "start_date", "end_date", "last_position");
                    var query = HttpUtility.ParseQueryString(_handler.Requests[0].RequestUri.Query);
                    Assert.That(query["format"], Is.EqualTo(format));
                    Assert.That(query["time_period"], Is.EqualTo("custom"));
                    Assert.That(query["start_date"], Is.EqualTo("0"));
                    Assert.That(query["end_date"], Is.EqualTo("4102444800"));
                    Assert.That(query["last_position"], Is.EqualTo("0"));
                    AssertCompleted(0);
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
            Assert.That(parameters.RouteId, Is.EqualTo(routeId));
            Assert.That(parameters.Format, Is.EqualTo(format));
            Assert.That(parameters.TimePeriod, Is.EqualTo("custom"));
            Assert.That(parameters.StartDate, Is.EqualTo(0));
            Assert.That(parameters.EndDate, Is.EqualTo(4102444800L));
            Assert.That(parameters.LastPosition, Is.False);
            Assert.That(parameters.MemberId, Is.EqualTo(42));
            Assert.That(parameters.ParametersCollection, Is.SameAs(collection));
            Assert.That(collection.AllKeys, Is.EqualTo(new[] { "route_id", "api_key", "extra" }));
            Assert.That(collection["route_id"], Is.EqualTo("ignored-route"));
            Assert.That(collection["api_key"], Is.EqualTo("ignored-synthetic-key"));
            Assert.That(collection["extra"], Is.EqualTo("untouched"));
        }

        [TestCase(false, TestName = "PeriodDefaults_Sync")]
        [TestCase(true, TestName = "PeriodDefaults_Async")]
        public async Task PeriodDefaults(bool asynchronous)
        {
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                var parameters = new GPSParameters { RouteId = RouteId };
                AssertSuccess(await Read(manager, parameters, asynchronous).ConfigureAwait(false), Binary);
                AssertQuery(0, RouteId, "route_id");
                AssertCompleted(0);
                parameters.LastPosition = true;
                foreach (var period in new[] { "today", "yesterday", "thismonth", "7days", "14days", "30days", "60days", "90days", "all_time" })
                {
                    parameters.TimePeriod = period;
                    AssertSuccess(await Read(manager, parameters, asynchronous).ConfigureAwait(false), Binary);
                    var index = _handler.Requests.Count - 1;
                    AssertQuery(index, RouteId, "route_id", "time_period", "last_position");
                    var query = HttpUtility.ParseQueryString(_handler.Requests[index].RequestUri.Query);
                    Assert.That(query["time_period"], Is.EqualTo(period));
                    Assert.That(query["last_position"], Is.EqualTo("1"));
                    AssertCompleted(index);
                }
            }
        }

        [TestCase(false, TestName = "Binary_Sync")]
        [TestCase(true, TestName = "Binary_Async")]
        public async Task BinaryResponse(bool asynchronous)
        {
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                AssertSuccess(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), Binary);
                AssertCompleted(0);
            }
        }

        [TestCase(false, TestName = "Empty_Sync")]
        [TestCase(true, TestName = "Empty_Async")]
        public async Task EmptyResponse(bool asynchronous)
        {
            _handler.Payload = Array.Empty<byte>();
            _handler.Status = HttpStatusCode.NoContent;
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                AssertSuccess(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), Array.Empty<byte>());
                AssertCompleted(0);
            }
        }

        [TestCase(302, false, TestName = "Http302_Sync")]
        [TestCase(302, true, TestName = "Http302_Async")]
        [TestCase(400, false, TestName = "Http400_Sync")]
        [TestCase(400, true, TestName = "Http400_Async")]
        [TestCase(503, false, TestName = "Http503_Sync")]
        [TestCase(503, true, TestName = "Http503_Async")]
        public async Task HttpFailure(int status, bool asynchronous)
        {
            _handler.Status = (HttpStatusCode)status;
            _handler.Payload = Encoding.UTF8.GetBytes("untrusted-response-marker");
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                AssertFailure(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), status);
                Assert.That(_handler.Requests.Count, Is.EqualTo(1));
                AssertQuery(0, RouteId, "route_id", "format");
                AssertCompleted(0);
            }
        }

        [TestCase(false, TestName = "Faults_Sync")]
        [TestCase(true, TestName = "Faults_Async")]
        public async Task Faults(bool asynchronous)
        {
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                _handler.TransportFailure = true;
                AssertFailure(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), 0);
                AssertRequestDisposed(_handler.Requests[0]);
                _handler.TransportFailure = false;
                _handler.ReadFailure = true;
                AssertFailure(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), 0);
                Assert.That(_handler.Requests.Count, Is.EqualTo(2));
                Assert.That(_handler.Responses.Single().Disposed, Is.True);
                Assert.That(_handler.Contents.Single().Disposed, Is.True);
                AssertRequestDisposed(_handler.Requests[1]);
            }
        }

        [TestCase(false, TestName = "Invalid_Sync")]
        [TestCase(true, TestName = "Invalid_Async")]
        public async Task Invalid(bool asynchronous)
        {
            var invalid = new GPSParameters[]
            {
                null,
                new GPSParameters(),
                new GPSParameters { RouteId = " \t" },
                new GPSParameters
                {
                    RouteId = RouteId,
                    Format = "unsupported"
                },
                new GPSParameters
                {
                    RouteId = RouteId,
                    TimePeriod = "unsupported"
                },
                new GPSParameters
                {
                    RouteId = RouteId,
                    TimePeriod = "custom",
                    StartDate = 0
                },
                new GPSParameters
                {
                    RouteId = RouteId,
                    TimePeriod = "custom",
                    EndDate = 1
                },
                new GPSParameters
                {
                    RouteId = RouteId,
                    TimePeriod = "custom",
                    StartDate = 2,
                    EndDate = 1
                },
                new GPSParameters
                {
                    RouteId = RouteId,
                    StartDate = 0,
                    EndDate = 1
                }
            };
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
                foreach (var parameters in invalid)
                    AssertFailure(await Read(manager, parameters, asynchronous).ConfigureAwait(false), 0);
            using (var manager = new FormattedDeviceHistoryManager(""))
                AssertFailure(await Read(manager, Basic(), asynchronous).ConfigureAwait(false), 0);
            Assert.That(_factoryCalls, Is.Zero);
            Assert.That(_handler.Requests, Is.Empty);
        }

        [Test]
        public async Task AsyncWaitsForBodyAndSnapshotsInput()
        {
            _handler.GateBody = true;
            var parameters = Basic();
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                var pending = manager.GetDeviceLocationHistoryAsync(parameters);
                await WaitForBody(pending).ConfigureAwait(false);
                try
                {
                    Assert.That(pending.IsCompleted, Is.False);
                    parameters.RouteId = "changed";
                    parameters.Format = "txt";
                }
                finally
                {
                    _handler.ReleaseBody.TrySetResult(true);
                }
                AssertSuccess(await pending.WaitAsync(CheckpointTimeout).ConfigureAwait(false), Binary);
                AssertQuery(0, RouteId, "route_id", "format");
                Assert.That(HttpUtility.ParseQueryString(_handler.Requests[0].RequestUri.Query)["format"], Is.EqualTo("json"));
                AssertCompleted(0);
            }
        }

        [Test]
        public async Task CancellationBeforeSend()
        {
            using (var cancellation = new CancellationTokenSource())
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                cancellation.Cancel();
                AssertFailure(await manager.GetDeviceLocationHistoryAsync(Basic(), cancellation.Token).ConfigureAwait(false), 0);
                Assert.That(_handler.Requests, Is.Empty);
                Assert.That(_factoryCalls, Is.Zero);
            }
        }

        [Test]
        public async Task CancellationDuringBody()
        {
            _handler.GateBody = true;
            using (var cancellation = new CancellationTokenSource())
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                var pending = manager.GetDeviceLocationHistoryAsync(Basic(), cancellation.Token);
                await WaitForBody(pending).ConfigureAwait(false);
                try
                {
                    cancellation.Cancel();
                    AssertFailure(await pending.WaitAsync(CheckpointTimeout).ConfigureAwait(false), 0);
                    AssertCompleted(0);
                }
                finally
                {
                    _handler.ReleaseBody.TrySetResult(true);
                }
            }
        }

        [Test]
        public async Task RepeatedCalls()
        {
            using (var manager = new FormattedDeviceHistoryManager(ApiKey))
            {
                AssertSuccess(await Read(manager, Basic(), false).ConfigureAwait(false), Binary);
                AssertSuccess(await Read(manager, Basic(), true).ConfigureAwait(false), Binary);
                Assert.That(_factoryCalls, Is.EqualTo(1));
                Assert.That(_handler.Disposed, Is.False);
                AssertCompleted(0);
                AssertCompleted(1);
            }
            Assert.That(_handler.Disposed, Is.True);
        }

        [TestCase(false, TestName = "Example_Success")]
        [TestCase(true, TestName = "Example_Failure")]
        public async Task Example(bool failure)
        {
            if (failure) _handler.Status = HttpStatusCode.BadRequest;
            using (var destination = new MemoryStream())
            {
                destination.WriteByte(0x42);
                var error = await FormattedDeviceHistoryExample.WriteCsvAsync(ApiKey, RouteId, destination).ConfigureAwait(false);
                Assert.That(error == null, Is.EqualTo(!failure));
                Assert.That(destination.ToArray(), Is.EqualTo(failure ? new byte[] { 0x42 } : new byte[] { 0x42 }.Concat(Binary).ToArray()));
                Assert.That(destination.CanWrite, Is.True);
                AssertQuery(0, RouteId, "route_id", "format", "time_period");
                var query = HttpUtility.ParseQueryString(_handler.Requests[0].RequestUri.Query);
                Assert.That(query["format"], Is.EqualTo("csv"));
                Assert.That(query["time_period"], Is.EqualTo("today"));
                AssertCompleted(0);
                Assert.That(_handler.Disposed, Is.True);
            }
        }

        private static GPSParameters Basic() => new GPSParameters
        {
            RouteId = RouteId,
            Format = "json"
        };

        private static Task<Tuple<byte[], ResultResponse>> Read(FormattedDeviceHistoryManager manager, GPSParameters parameters, bool asynchronous)
        {
            if (asynchronous) return manager.GetDeviceLocationHistoryAsync(parameters);
            var bytes = manager.GetDeviceLocationHistory(parameters, out var error);
            return Task.FromResult(Tuple.Create(bytes, error));
        }

        private void AssertQuery(int index, string routeId, params string[] keys)
        {
            var request = _handler.Requests[index];
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(request.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://api.route4me.com/api/track/get_device_location.php"));
            Assert.That(request.RequestUri.Fragment, Is.Empty);
            Assert.That(request.RequestUri.Query, Does.Contain("route_id=" + Uri.EscapeDataString(routeId)));
            var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
            Assert.That(query.AllKeys, Is.EquivalentTo(keys));
            foreach (var key in keys) Assert.That(query.GetValues(key).Length, Is.EqualTo(1));
            Assert.That(query["route_id"], Is.EqualTo(routeId));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(request.Headers.Authorization.Scheme, Is.EqualTo("Bearer"));
            Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo(ApiKey));
            Assert.That(request.Headers.Contains("Cookie"), Is.False);
            Assert.That(request.Content, Is.Null);
            Assert.That(_handler.RedirectsEnabled, Is.False);
            Assert.That(_handler.CookiesEnabled, Is.False);
        }

        private static void AssertSuccess(Tuple<byte[], ResultResponse> result, byte[] expected)
        {
            Assert.That(result.Item1, Is.Not.Null.And.EqualTo(expected));
            Assert.That(result.Item2, Is.Null);
        }

        private static void AssertFailure(Tuple<byte[], ResultResponse> result, int code)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Code, Is.EqualTo(code));
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            var error = string.Join(" ", result.Item2.Messages["Error"]);
            Assert.That(error, Does.Not.Contain(ApiKey).And.Not.Contain("untrusted-").And.Not.Contain("https://"));
        }

        private void AssertCompleted(int index)
        {
            Assert.That(_handler.Responses[index].Disposed, Is.True);
            Assert.That(_handler.Contents[index].Disposed, Is.True);
            AssertRequestDisposed(_handler.Requests[index]);
        }

        private static void AssertRequestDisposed(HttpRequestMessage request)
        {
            Assert.Throws<ObjectDisposedException>(() => request.Content = null);
        }

        private async Task WaitForBody(Task<Tuple<byte[], ResultResponse>> pending)
        {
            var first = await Task.WhenAny(pending, _handler.BodyEntered.Task).WaitAsync(CheckpointTimeout).ConfigureAwait(false);
            Assert.That(first, Is.SameAs(_handler.BodyEntered.Task));
        }

        private sealed class HistoryHandler : DelegatingHandler
        {
            public HistoryHandler() : base(new HttpClientHandler()) { }
            public byte[] Payload { get; set; } = Binary;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool TransportFailure { get; set; }
            public bool ReadFailure { get; set; }
            public bool GateBody { get; set; }
            public bool Disposed { get; private set; }
            public bool RedirectsEnabled { get; private set; }
            public bool CookiesEnabled { get; private set; }
            public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();
            public List<OwnedResponse> Responses { get; } = new List<OwnedResponse>();
            public List<OwnedContent> Contents { get; } = new List<OwnedContent>();
            public TaskCompletionSource<bool> BodyEntered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> ReleaseBody { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                var transport = (HttpClientHandler)InnerHandler;
                RedirectsEnabled = transport.AllowAutoRedirect;
                CookiesEnabled = transport.UseCookies;
                if (TransportFailure) throw new HttpRequestException("untrusted-transport-marker");
                var content = new OwnedContent(this);
                var response = new OwnedResponse(Status)
                {
                    Content = content,
                    ReasonPhrase = "untrusted-reason-marker"
                };
                if (Status == HttpStatusCode.Redirect) response.Headers.Location = new Uri("https://redirect.invalid/history");
                Contents.Add(content);
                Responses.Add(response);
                // Never delegate to InnerHandler: every response is synthetic.
                return Task.FromResult<HttpResponseMessage>(response);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class OwnedResponse : HttpResponseMessage
        {
            public OwnedResponse(HttpStatusCode status) : base(status) { }
            public bool Disposed { get; private set; }
            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class OwnedContent : HttpContent
        {
            private readonly HistoryHandler _owner;
            public OwnedContent(HistoryHandler owner) { _owner = owner; }
            public bool Disposed { get; private set; }
            protected override bool TryComputeLength(out long length) { length = 0; return false; }
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) => WriteAsync(stream, CancellationToken.None);
            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context, CancellationToken cancellationToken) => WriteAsync(stream, cancellationToken);

            private async Task WriteAsync(Stream stream, CancellationToken cancellationToken)
            {
                _owner.BodyEntered.TrySetResult(true);
                if (_owner.GateBody) await _owner.ReleaseBody.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                if (_owner.ReadFailure) throw new IOException("untrusted-body-marker");
                await stream.WriteAsync(_owner.Payload, 0, _owner.Payload.Length, cancellationToken).ConfigureAwait(false);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}