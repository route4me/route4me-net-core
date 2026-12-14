using System;
using System.Collections;
using System.IO;
using System.Linq;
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
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class MemberUsersTests
    {
        private const string Key = "fixture-member-users-key";
        private const string Users = " \r\n[ {\"member_id\":\"0042\",\"member_email\":\"private@example.invalid\","
            + "\"custom\":{\"enabled\":false,\"count\":0,\"tags\":[\"fixture Ω\",null],"
            + "\"amount\":12345678901234567890.1234567890123456789}},\n"
            + "{\"member_id\":42,\"custom\":{\"child\":{\"date\":\"2026-12-06T04:05:06.123456789+05:45\"}}} ]\t\n";

        private readonly string _origin = new Uri(R4MEInfrastructureSettings.MainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;
        private MemberUsersHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new MemberUsersHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", Key);
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
        }

        [TearDown]
        public void RestoreTransport()
        {
            Console.SetOut(_previousOutput);
            _output.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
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

        [TestCase(false, 25, 0, TestName = "MemberUsers_Request_sync_zero")]
        [TestCase(true, 25, 0, TestName = "MemberUsers_Request_async_zero")]
        [TestCase(false, 2, 9, TestName = "MemberUsers_Request_sync_page")]
        [TestCase(true, 2, 9, TestName = "MemberUsers_Request_async_page")]
        public async Task ReadsTheRequestedPageWithoutChangingResponseText(bool asynchronous, int limit, int offset)
        {
            _handler.Body = Users;
            var result = await Read(asynchronous, limit, offset);
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1, Is.EqualTo(Users));
            AssertPageRequest(limit, offset);
        }

        [TestCase(65001, false, TestName = "MemberUsers_Body_utf8_bom")]
        [TestCase(1200, false, TestName = "MemberUsers_Body_utf16_le")]
        [TestCase(1201, false, TestName = "MemberUsers_Body_utf16_be")]
        [TestCase(12000, false, TestName = "MemberUsers_Body_utf32_le")]
        [TestCase(12001, false, TestName = "MemberUsers_Body_utf32_be")]
        [TestCase(65001, true, TestName = "MemberUsers_Body_read_failure")]
        public async Task AsynchronousListingAwaitsAndClosesItsBody(int codePage, bool failAfterFirstChunk)
        {
            var encoding = Encoding.GetEncoding(codePage);
            var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(Users)).ToArray();
            var stream = new DelayedBodyStream(bytes, failAfterFirstChunk);
            _handler.BodyStream = stream;

            // Observe the task returned by the public method separately from completion of its body read.
            var invocation = Task.Factory.StartNew(() => new Route4MeManager(Key).GetMemberUsersAsync(2, 9),
                CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
            var operation = invocation.Unwrap();
            Tuple<string, string> result;
            try
            {
                var deadline = Task.Delay(TimeSpan.FromSeconds(10));
                Assert.That(await Task.WhenAny(stream.Started.Task, operation, deadline), Is.SameAs(stream.Started.Task));
                Assert.That(await Task.WhenAny(invocation, deadline), Is.SameAs(invocation));
                Assert.That(operation.IsCompleted, Is.False);
                Assert.That(stream.IsDisposed, Is.False);
            }
            finally
            {
                stream.Release.TrySetResult(true);
                result = await operation.WaitAsync(TimeSpan.FromSeconds(10));
            }

            Assert.That(stream.SyncReads, Is.Zero);
            Assert.That(stream.AsyncReads, Is.GreaterThan(1));
            Assert.That(stream.IsDisposed, Is.True);
            AssertPageRequest(2, 9);
            if (failAfterFirstChunk)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.EqualTo("fixture body read failed"));
            }
            else
            {
                Assert.That(result.Item1, Is.EqualTo(Users));
                Assert.That(result.Item2, Is.Empty);
            }
        }

        [TestCase(false, "[]", TestName = "MemberUsers_Shape_sync_empty_array")]
        [TestCase(true, "null", TestName = "MemberUsers_Shape_async_null")]
        [TestCase(false, "", TestName = "MemberUsers_Shape_sync_empty_body")]
        [TestCase(false, "{\"results\":[]}", TestName = "MemberUsers_Shape_sync_envelope")]
        [TestCase(true, "[", TestName = "MemberUsers_Shape_async_malformed")]
        public async Task PassesThroughBodiesWithoutJsonInterpretation(bool asynchronous, string body)
        {
            _handler.Body = body;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.EqualTo(body));
            Assert.That(result.Item2, Is.Empty);
            AssertPageRequest(25, 0);
        }

        [TestCase(false, 400, TestName = "MemberUsers_Http_sync_400")]
        [TestCase(true, 503, TestName = "MemberUsers_Http_async_503")]
        public async Task RejectsHttpErrorsEvenWhenTheBodyIsAnArray(bool asynchronous, int status)
        {
            _handler.Body = Users;
            _handler.Status = (HttpStatusCode)status;
            var result = await Read(asynchronous);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            AssertPageRequest(25, 0);
        }

        [TestCase(false, TestName = "MemberUsers_Legacy_sync")]
        [TestCase(true, TestName = "MemberUsers_Legacy_async")]
        public async Task LegacyUsersRetainsItsEndpointAndResultsEnvelope(bool asynchronous)
        {
            _handler.Body = "{\"results\":[{\"member_id\":\"0042\",\"member_email\":\"old@example.invalid\"}]}";
            var manager = new Route4MeManager(Key);
#pragma warning disable CS0618
            var result = asynchronous
                ? await manager.GetUsersAsync(new GenericParameters())
                : Tuple.Create(manager.GetUsers(new GenericParameters(), out var error), error);
#pragma warning restore CS0618
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1.Results, Has.Length.EqualTo(1));
            Assert.That(result.Item1.Results[0].MemberId, Is.EqualTo("0042"));
            Assert.That(result.Item1.Results[0].MemberEmail, Is.EqualTo("old@example.invalid"));
            AssertRequest("/api.v4/user.php");
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["limit"], Is.Null);
            Assert.That(query["offset"], Is.Null);
        }

        [TestCase(false, TestName = "MemberUsers_Example_populated")]
        [TestCase(true, TestName = "MemberUsers_Example_empty")]
        public async Task ExamplePrintsOnlyTheReturnedCount(bool empty)
        {
            _handler.Body = empty ? "[]" : Users;
            var result = await MemberUsersExample.RunAsync(new[] { "member-users", "25", "0" });
            Assert.That(result, Is.Zero);
            Assert.That(_output.ToString(), Is.EqualTo("Member users returned: " + (empty ? 0 : 2) + Environment.NewLine));
            AssertPageRequest(25, 0);
        }

        [TestCase(0, TestName = "MemberUsers_Example_object")]
        [TestCase(1, TestName = "MemberUsers_Example_http_error")]
        [TestCase(2, TestName = "MemberUsers_Example_malformed")]
        public async Task ExampleReportsUnavailableWithoutPrintingResponseData(int scenario)
        {
            var bodies = new[] { "{\"secret\":\"fixture-private\"}", Users, "[fixture-private" };
            _handler.Body = bodies[scenario];
            if (scenario == 1) _handler.Status = HttpStatusCode.BadRequest;
            var result = await MemberUsersExample.RunAsync(new[] { "member-users", "25", "0" });
            Assert.That(result, Is.EqualTo(1));
            Assert.That(_output.ToString(), Is.EqualTo("Member user list unavailable." + Environment.NewLine));
            AssertPageRequest(25, 0);
        }

        [Test]
        public async Task MemberUsers_Example_help()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            var result = await MemberUsersExample.RunAsync(new[] { "member-users", "--help" });
            Assert.That(result, Is.Zero);
            Assert.That(_output.ToString(), Is.EqualTo("Usage: member-users <limit> <offset>" + Environment.NewLine));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [TestCase(false, TestName = "MemberUsers_Example_invalid_missing_offset")]
        [TestCase(true, TestName = "MemberUsers_Example_invalid_negative_offset")]
        public async Task ExampleRejectsInvalidInputBeforeSending(bool negativeOffset)
        {
            var input = negativeOffset ? new[] { "member-users", "25", "-1" } : new[] { "member-users", "25" };
            var result = await MemberUsersExample.RunAsync(input);
            Assert.That(result, Is.EqualTo(2));
            Assert.That(_output.ToString(), Is.EqualTo("Usage: member-users <limit> <offset>" + Environment.NewLine));
            Assert.That(_handler.Requests, Is.Zero);
        }

        [TestCase(null, TestName = "MemberUsers_Example_missing_key")]
        public async Task ExampleRequiresAnExplicitKeyBeforeSending(string key)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", key);
            var result = await MemberUsersExample.RunAsync(new[] { "member-users", "25", "0" });
            Assert.That(result, Is.EqualTo(2));
            Assert.That(_output.ToString(), Is.EqualTo("Set ROUTE4ME_API_KEY before listing member users." + Environment.NewLine));
            Assert.That(_handler.Requests, Is.Zero);
        }

        private static async Task<Tuple<string, string>> Read(bool asynchronous, int limit = 25, int offset = 0)
        {
            var manager = new Route4MeManager(Key);
            if (asynchronous) return await manager.GetMemberUsersAsync(limit, offset);
            var result = manager.GetMemberUsers(limit, offset, out var error);
            return Tuple.Create(result, error);
        }

        private void AssertPageRequest(int limit, int offset)
        {
            AssertRequest("/api/member/view_users.php");
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.GetValues("limit"), Is.EqualTo(new[] { limit.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
            Assert.That(query.GetValues("offset"), Is.EqualTo(new[] { offset.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
        }

        private void AssertRequest(string path)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(_origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo(path));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_handler.HasAuthorization, Is.False);
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query).GetValues("api_key"), Is.EqualTo(new[] { Key }));
        }

        private sealed class DelayedBodyStream : Stream
        {
            private readonly MemoryStream _source;
            private readonly bool _failAfterFirstChunk;

            public DelayedBodyStream(byte[] bytes, bool failAfterFirstChunk)
            {
                _source = new MemoryStream(bytes);
                _failAfterFirstChunk = failAfterFirstChunk;
            }

            public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public int SyncReads { get; private set; }
            public int AsyncReads { get; private set; }
            public bool IsDisposed { get; private set; }
            public override bool CanRead => !IsDisposed;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                SyncReads++;
                throw new IOException("fixture does not support synchronous reads");
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token)
                => ReadAsync(buffer.AsMemory(offset, count), token).AsTask();

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
            {
                AsyncReads++;
                Started.TrySetResult(true);
                await Release.Task.ConfigureAwait(false);
                if (_failAfterFirstChunk && _source.Position != 0) throw new IOException("fixture body read failed");
                return await _source.ReadAsync(buffer.Slice(0, Math.Min(17, buffer.Length)), token).ConfigureAwait(false);
            }

            public override void Flush() => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    IsDisposed = true;
                    _source.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        private sealed class MemberUsersHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "[]";
            public Stream BodyStream { get; set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasContent { get; private set; }
            public bool HasAuthorization { get; private set; }
            public HttpResponseMessage Response { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasContent = request.Content != null;
                HasAuthorization = request.Headers.Authorization != null;
                Response = new HttpResponseMessage(Status)
                {
                    Content = BodyStream == null ? new StringContent(Body) : new StreamContent(BodyStream)
                };
                return Task.FromResult(Response);
            }
        }
    }
}