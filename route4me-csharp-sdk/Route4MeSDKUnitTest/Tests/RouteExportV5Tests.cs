using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

using Route4MeSDKTest.Examples.Routes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteExportV5Tests
    {
        private const string ApiKey = "offline-export-key";
        private const string RouteId = "route-one";
        private static readonly byte[] BinaryFile = { 0xEF, 0xBB, 0xBF, 0x61, 0x0D, 0x0A, 0x00, 0xFF };
        private Func<HttpMessageHandler> _previousFactory;
        private TimeSpan _previousTimeout;
        private ExportHandler _handler;
        private int _factoryCalls;

        [SetUp]
        public void SetUp()
        {
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousTimeout = Route4MeConfig.HttpTimeout;
            _handler = new ExportHandler();
            _factoryCalls = 0;
            Route4MeConfig.HttpTimeout = TimeSpan.FromSeconds(30);
            Route4MeConfig.HttpMessageHandlerFactory = () =>
            {
                _factoryCalls++;
                return new WrappedTransport(_handler);
            };
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            Route4MeConfig.HttpTimeout = _previousTimeout;
            foreach (var stream in _handler.Streams) stream.ReleaseRead.TrySetResult(true);
            _handler.Dispose();
        }

        [TestCase(false, TestName = "DefaultRequest_Sync")]
        [TestCase(true, TestName = "DefaultRequest_Async")]
        public async Task DefaultRequest(bool asynchronous)
        {
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous).ConfigureAwait(false);
                Assert.That(result.Item1, Is.EqualTo(BinaryFile));
                Assert.That(result.Item2, Is.Null);
                AssertRequest(RouteId);
                Assert.That(JToken.DeepEquals(_handler.Bodies.Single(), JObject.Parse("{\"format\":\"csv\",\"all_custom_fields\":true}")), Is.True);
                AssertCompletedRequest(0);
                Assert.That(_handler.Disposed, Is.False);
            }
            Assert.That(_handler.Disposed, Is.True);
        }

        [TestCase(false, TestName = "ExplicitOptions_Sync")]
        [TestCase(true, TestName = "ExplicitOptions_Async")]
        public async Task ExplicitOptions(bool asynchronous)
        {
            const string routeId = "route /+?#%2F\u96EA";
            var columns = new[] { "second", "first", "second", "column & \u96EA" };
            var originalColumns = (string[])columns.Clone();
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous, routeId, "xml", false, columns).ConfigureAwait(false);
                Assert.That(result.Item2, Is.Null);
                AssertRequest(routeId);
                var body = _handler.Bodies.Single();
                Assert.That(body.Properties().Select(property => property.Name), Is.EquivalentTo(new[] { "format", "all_custom_fields", "columns" }));
                Assert.That((string)body["format"], Is.EqualTo("xml"));
                Assert.That(body["all_custom_fields"].Type, Is.EqualTo(JTokenType.Boolean));
                Assert.That((bool)body["all_custom_fields"], Is.False);
                Assert.That(body["columns"].Values<string>(), Is.EqualTo(originalColumns));
                Assert.That(columns, Is.EqualTo(originalColumns));
                AssertCompletedRequest(0);
            }
        }

        [TestCase(false, TestName = "EmptyColumnsAndFile_Sync")]
        [TestCase(true, TestName = "EmptyColumnsAndFile_Async")]
        public async Task EmptyColumnsAndFile(bool asynchronous)
        {
            _handler.Payload = Array.Empty<byte>();
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous, columns: Array.Empty<string>()).ConfigureAwait(false);
                Assert.That(result.Item1, Is.Not.Null.And.Empty);
                Assert.That(result.Item2, Is.Null);
                Assert.That(_handler.Bodies.Single()["columns"].Type, Is.EqualTo(JTokenType.Array));
                Assert.That(_handler.Bodies.Single()["columns"].HasValues, Is.False);
                AssertCompletedRequest(0);
            }
        }

        [TestCase(false, TestName = "InvalidInputs_Sync")]
        [TestCase(true, TestName = "InvalidInputs_Async")]
        public async Task InvalidInputs(bool asynchronous)
        {
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                foreach (var routeId in new[] { null, "", " \t", ".", ".." })
                    AssertFailure(await Export(manager, asynchronous, routeId).ConfigureAwait(false), 0);
                foreach (var format in new[] { null, "", " \t" })
                    AssertFailure(await Export(manager, asynchronous, format: format).ConfigureAwait(false), 0);
            }
            using (var manager = new RouteExportManagerV5(""))
                AssertFailure(await Export(manager, asynchronous).ConfigureAwait(false), 0);
            Assert.That(_factoryCalls, Is.Zero);
            Assert.That(_handler.Requests, Is.Empty);
        }

        [TestCase(302, false, TestName = "Http302_Sync")]
        [TestCase(302, true, TestName = "Http302_Async")]
        [TestCase(400, false, TestName = "Http400_Sync")]
        [TestCase(400, true, TestName = "Http400_Async")]
        [TestCase(500, false, TestName = "Http500_Sync")]
        [TestCase(500, true, TestName = "Http500_Async")]
        public async Task HttpFailure(int status, bool asynchronous)
        {
            _handler.Status = (HttpStatusCode)status;
            _handler.Payload = Encoding.UTF8.GetBytes("private-body-marker");
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous).ConfigureAwait(false);
                AssertFailure(result, status);
                Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Route export request failed (HTTP " + status + ")." }));
                Assert.That(_handler.Requests.Count, Is.EqualTo(1));
                AssertCompletedRequest(0);
            }
        }

        [TestCase(false, TestName = "TransportFailure_Sync")]
        [TestCase(true, TestName = "TransportFailure_Async")]
        public async Task TransportFailure(bool asynchronous)
        {
            _handler.TransportFailure = true;
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous).ConfigureAwait(false);
                AssertFailure(result, 0);
                Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Route export request failed." }));
                Assert.That(_handler.Requests.Count, Is.EqualTo(1));
                AssertRequestDisposed(_handler.Requests.Single());
            }
        }

        [TestCase(false, TestName = "BodyReadFailure_Sync")]
        [TestCase(true, TestName = "BodyReadFailure_Async")]
        public async Task BodyReadFailure(bool asynchronous)
        {
            _handler.ReadFailure = true;
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var result = await Export(manager, asynchronous).ConfigureAwait(false);
                AssertFailure(result, 0);
                Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Route export request failed." }));
                Assert.That(_handler.Requests.Count, Is.EqualTo(1));
                AssertCompletedRequest(0);
            }
        }

        [TestCase(false, TestName = "ManagerReuse_Sync")]
        [TestCase(true, TestName = "ManagerReuse_Async")]
        public async Task ManagerReuse(bool asynchronous)
        {
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                for (var index = 0; index < 2; index++)
                {
                    var result = await Export(manager, asynchronous).ConfigureAwait(false);
                    Assert.That(result.Item1, Is.EqualTo(BinaryFile));
                    Assert.That(result.Item2, Is.Null);
                    AssertCompletedRequest(index);
                    Assert.That(_handler.Disposed, Is.False);
                }
                Assert.That(_factoryCalls, Is.EqualTo(1));
                Assert.That(_handler.Requests.Count, Is.EqualTo(2));
            }
            Assert.That(_handler.Disposed, Is.True);
        }

        [Test]
        public async Task AsyncWaitsForBody()
        {
            _handler.GateReads = true;
            var columns = new[] { "original" };
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var pending = manager.ExportRouteAsync(RouteId, columns: columns);
                var stream = await WaitForBodyRead(pending).ConfigureAwait(false);
                try
                {
                    Assert.That(pending.IsCompleted, Is.False);
                    columns[0] = "changed";
                }
                finally
                {
                    stream.ReleaseRead.TrySetResult(true);
                }
                var result = await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                Assert.That(result.Item1, Is.EqualTo(BinaryFile));
                Assert.That(result.Item2, Is.Null);
                Assert.That(_handler.Bodies.Single()["columns"].Values<string>(), Is.EqualTo(new[] { "original" }));
                AssertCompletedRequest(0);
            }
        }

        [Test]
        public async Task CancellationBeforeSend()
        {
            using (var cancellation = new CancellationTokenSource())
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                cancellation.Cancel();
                var result = await manager.ExportRouteAsync(RouteId, cancellationToken: cancellation.Token).ConfigureAwait(false);
                AssertFailure(result, 0);
                Assert.That(_handler.Requests, Is.Empty);
            }
        }

        [Test]
        public async Task CancellationDuringBody()
        {
            _handler.GateReads = true;
            using (var cancellation = new CancellationTokenSource())
            using (var manager = new RouteExportManagerV5(ApiKey))
            {
                var pending = manager.ExportRouteAsync(RouteId, cancellationToken: cancellation.Token);
                var stream = await WaitForBodyRead(pending).ConfigureAwait(false);
                try
                {
                    cancellation.Cancel();
                    var result = await pending.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                    AssertFailure(result, 0);
                    Assert.That(result.Item2.Messages["Error"], Is.EqualTo(new[] { "Route export request was canceled or timed out." }));
                    AssertCompletedRequest(0);
                }
                finally
                {
                    stream.ReleaseRead.TrySetResult(true);
                }
            }
        }

        [Test]
        public async Task DisposedManagerDoesNotSend()
        {
            var manager = new RouteExportManagerV5(ApiKey);
            manager.Dispose();
            AssertFailure(await manager.ExportRouteAsync(RouteId).ConfigureAwait(false), 0);
            AssertFailure(await Export(manager, false).ConfigureAwait(false), 0);
            Assert.That(_factoryCalls, Is.Zero);
            Assert.That(_handler.Requests, Is.Empty);
        }

        [Test]
        public async Task ExampleWritesBytesAndLeavesDestinationOpen()
        {
            using (var destination = new MemoryStream())
            {
                var error = await ExportRouteFileExample.WriteAsync(ApiKey, RouteId, destination).ConfigureAwait(false);
                Assert.That(error, Is.Null);
                Assert.That(destination.ToArray(), Is.EqualTo(BinaryFile));
                Assert.That(destination.CanWrite, Is.True);
                AssertRequest(RouteId);
                AssertCompletedRequest(0);
                Assert.That(_handler.Disposed, Is.True);
            }
        }

        [Test]
        public async Task ExampleLeavesDestinationUntouchedOnError()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            using (var destination = new MemoryStream())
            {
                destination.WriteByte(0x42);
                var error = await ExportRouteFileExample.WriteAsync(ApiKey, RouteId, destination).ConfigureAwait(false);
                Assert.That(error, Is.Not.Null);
                Assert.That(error.Status, Is.False);
                Assert.That(destination.ToArray(), Is.EqualTo(new byte[] { 0x42 }));
                Assert.That(destination.Position, Is.EqualTo(1));
                Assert.That(destination.CanWrite, Is.True);
                AssertCompletedRequest(0);
                Assert.That(_handler.Disposed, Is.True);
            }
        }

        private static Task<Tuple<byte[], ResultResponse>> Export(RouteExportManagerV5 manager, bool asynchronous,
            string routeId = RouteId, string format = "csv", bool allCustomFields = true, string[] columns = null)
        {
            if (asynchronous) return manager.ExportRouteAsync(routeId, format, allCustomFields, columns);
            var bytes = manager.ExportRoute(routeId, out var error, format, allCustomFields, columns);
            return Task.FromResult(Tuple.Create(bytes, error));
        }

        private void AssertRequest(string routeId)
        {
            var request = _handler.Requests.Single();
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(request.RequestUri.Scheme, Is.EqualTo("https"));
            Assert.That(request.RequestUri.Host, Is.EqualTo("wh.route4me.com"));
            Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-export/" + Uri.EscapeDataString(routeId) + "/export"));
            Assert.That(request.RequestUri.Query, Is.Empty);
            Assert.That(request.RequestUri.Fragment, Is.Empty);
            Assert.That(request.Headers.Authorization.Scheme, Is.EqualTo("Bearer"));
            Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo(ApiKey));
            Assert.That(request.Headers.Contains("Cookie"), Is.False);
            Assert.That(_handler.AllowAutoRedirect, Is.False);
            Assert.That(_handler.UseCookies, Is.False);
            Assert.That(request.Content.Headers.ContentType.MediaType, Is.EqualTo("application/json"));
            Assert.That(request.Content.Headers.ContentType.CharSet, Is.EqualTo("utf-8").IgnoreCase);
        }

        private static void AssertFailure(Tuple<byte[], ResultResponse> result, int code)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Code, Is.EqualTo(code));
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
        }

        private void AssertCompletedRequest(int index)
        {
            Assert.That(_handler.Responses[index].Disposed, Is.True);
            Assert.That(_handler.Streams[index].Disposed, Is.True);
            AssertRequestDisposed(_handler.Requests[index]);
        }

        private static void AssertRequestDisposed(HttpRequestMessage request)
        {
            Assert.Throws<ObjectDisposedException>(() => request.Content = null);
            Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            {
                await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            });
        }

        private async Task<ResponseStream> WaitForBodyRead(Task<Tuple<byte[], ResultResponse>> pending)
        {
            Assert.That(await Task.WhenAny(pending, _handler.ResponseCreated.Task).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false), Is.SameAs(_handler.ResponseCreated.Task));
            var stream = _handler.Streams.Single();
            Assert.That(await Task.WhenAny(pending, stream.ReadEntered.Task).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false), Is.SameAs(stream.ReadEntered.Task));
            return stream;
        }

        private sealed class WrappedTransport : DelegatingHandler
        {
            public WrappedTransport(HttpMessageHandler inner) : base(inner) { }
        }

        private sealed class ExportHandler : HttpMessageHandler
        {
            public bool AllowAutoRedirect { get; set; } = true;
            public bool UseCookies { get; set; } = true;
            public byte[] Payload { get; set; } = BinaryFile;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool TransportFailure { get; set; }
            public bool ReadFailure { get; set; }
            public bool GateReads { get; set; }
            public bool Disposed { get; private set; }
            public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();
            public List<JObject> Bodies { get; } = new List<JObject>();
            public List<TrackedResponse> Responses { get; } = new List<TrackedResponse>();
            public List<ResponseStream> Streams { get; } = new List<ResponseStream>();
            public TaskCompletionSource<bool> ResponseCreated { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                Bodies.Add(JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false)));
                if (TransportFailure) throw new HttpRequestException("private-transport-marker");
                var stream = new ResponseStream(Payload, GateReads, ReadFailure);
                var response = new TrackedResponse(Status)
                {
                    Content = new StreamContent(stream),
                    ReasonPhrase = "private-reason-marker"
                };
                if ((int)Status == 302) response.Headers.Location = new Uri("https://export-target.invalid/file");
                Streams.Add(stream);
                Responses.Add(response);
                ResponseCreated.TrySetResult(true);
                return response;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class TrackedResponse : HttpResponseMessage
        {
            public TrackedResponse(HttpStatusCode status) : base(status) { }
            public bool Disposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Disposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class ResponseStream : Stream
        {
            private readonly MemoryStream _inner;
            private readonly bool _gateReads;
            private readonly bool _readFailure;

            public ResponseStream(byte[] bytes, bool gateReads, bool readFailure)
            {
                _inner = new MemoryStream(bytes, false);
                _gateReads = gateReads;
                _readFailure = readFailure;
            }

            public bool Disposed { get; private set; }
            public TaskCompletionSource<bool> ReadEntered { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> ReleaseRead { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public override bool CanRead => !Disposed;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() => throw new NotSupportedException();
            public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Expected asynchronous response reads.");
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                ReadEntered.TrySetResult(true);
                if (_gateReads) await ReleaseRead.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                if (_readFailure) throw new IOException("private-read-marker");
                return await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    Disposed = true;
                    _inner.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
