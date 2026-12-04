using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class TeamFileUploadTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.TeamFiles).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private UploadHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new UploadHandler();
            lock (_cacheLock)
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
        }

        [Test]
        public async Task UploadPreservesFileAndRawResponse(
            [Values(false, true)] bool asynchronous,
            [Values(null, "", "dispatch")] string tags,
            [Values(false, true)] bool emptyFile)
        {
            var manager = new TeamManagementManagerV5("fixture");
            var contents = emptyFile ? new byte[0] : new byte[] { 0, 128, 255, 9 };
            _handler.Response = emptyFile ? "\"accepted\"" : "{\"id\":7,\"tags\":[\"dispatch\"]}";
            string body;
            if (asynchronous)
            {
                var result = await manager.UploadTeamFileAsync("sample file.csv", contents, tags);
                Assert.That(result.Item2, Is.Null);
                body = result.Item1;
            }
            else
            {
                body = manager.UploadTeamFile("sample file.csv", contents, out var error, tags);
                Assert.That(error, Is.Null);
            }

            Assert.That(body, Is.EqualTo(_handler.Response));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/team/files"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
            Assert.That(_handler.MediaType, Is.EqualTo("multipart/form-data"));
            Assert.That(_handler.FileName, Is.EqualTo("sample file.csv"));
            Assert.That(_handler.FileType, Is.EqualTo("application/octet-stream"));
            Assert.That(_handler.FileBytes, Is.EqualTo(contents));
            Assert.That(_handler.Tags, Is.EqualTo(tags));
            Assert.That(_handler.PartCount, Is.EqualTo(tags == null ? 1 : 2));
            Assert.ThrowsAsync<ObjectDisposedException>(async () => { await _handler.RequestBody.ReadAsByteArrayAsync(); });
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RejectedFileReturnsError(bool asynchronous)
        {
            var manager = new TeamManagementManagerV5("fixture");
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.Response = "{\"id\":7}";
            if (asynchronous)
            {
                var result = await manager.UploadTeamFileAsync("sample.csv", new byte[0]);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(manager.UploadTeamFile("sample.csv", new byte[0], out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.ThrowsAsync<ObjectDisposedException>(async () => { await _handler.RequestBody.ReadAsByteArrayAsync(); });
        }

        [Test]
        public async Task InvalidInputDoesNotStartUpload(
            [Values(false, true)] bool asynchronous,
            [Values(null, "", ".", "..", "dir/file.txt", "dir\\file.txt", "no-contents")] string name)
        {
            var manager = new TeamManagementManagerV5("fixture");
            var contents = name == "no-contents" ? null : new byte[0];
            if (asynchronous)
            {
                var result = await manager.UploadTeamFileAsync(name, contents);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(manager.UploadTeamFile(name, contents, out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            Assert.That(_handler.Requests, Is.Zero);
        }

        private sealed class UploadHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Response { get; set; }
            public int Requests { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public string FileName { get; private set; }
            public string FileType { get; private set; }
            public byte[] FileBytes { get; private set; }
            public string Tags { get; private set; }
            public int PartCount { get; private set; }
            public HttpContent RequestBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Uri = request.RequestUri;
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                RequestBody = request.Content;
                MediaType = RequestBody.Headers.ContentType.MediaType;
                foreach (var part in (MultipartFormDataContent)RequestBody)
                {
                    PartCount++;
                    var disposition = part.Headers.ContentDisposition;
                    switch (disposition.Name.Trim('"'))
                    {
                        case "upload_file":
                            FileName = disposition.FileName.Trim('"');
                            FileType = part.Headers.ContentType.MediaType;
                            FileBytes = await part.ReadAsByteArrayAsync().ConfigureAwait(false);
                            break;
                        case "tags":
                            Tags = await part.ReadAsStringAsync().ConfigureAwait(false);
                            break;
                        default:
                            throw new InvalidOperationException("Unexpected upload part.");
                    }
                }
                return new HttpResponseMessage(Status)
                {
                    Content = new StringContent(Response)
                };
            }
        }
    }
}