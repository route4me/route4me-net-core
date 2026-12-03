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
using Route4MeSDK.DataTypes.V5.Notes;
using Route4MeSDK.QueryTypes.V5.Notes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteNoteUploadTypeTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.Notes).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private NoteHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new NoteHandler();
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

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(false, "dropoff")]
        [TestCase(true, "dropoff")]
        [TestCase(false, "")]
        [TestCase(true, "")]
        public async Task CreateNotePreservesOptionalUploadType(bool asynchronous, string uploadType)
        {
            var manager = new NotesManagerV5("fixture");
            var request = new NoteStoreRequest
            {
                RouteId = "fixture-route",
                StrNoteContents = "left at reception",
                AddressId = 42,
                DeviceType = "web",
                DevLat = 0,
                UploadType = uploadType
            };
            RouteNoteResource note;
            if (asynchronous)
            {
                var result = await manager.CreateNoteAsync(request);
                Assert.That(result.Item2, Is.Null);
                note = result.Item1;
            }
            else
            {
                note = manager.CreateNote(request, out var error);
                Assert.That(error, Is.Null);
            }

            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/notes"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("upload_type"));
            Assert.That(_handler.Body["route_id"]?.Value<string>(), Is.EqualTo(request.RouteId));
            Assert.That(_handler.Body["strNoteContents"]?.Value<string>(), Is.EqualTo(request.StrNoteContents));
            Assert.That(_handler.Body["address_id"]?.Value<long>(), Is.EqualTo(42));
            Assert.That(_handler.Body["dev_lat"]?.Value<double>(), Is.EqualTo(0));
            Assert.That(_handler.Body["device_type"]?.Value<string>(), Is.EqualTo("web"));
            if (uploadType == null)
                Assert.That(_handler.Body.Property("upload_type"), Is.Null);
            else
                Assert.That(_handler.Body["upload_type"]?.Value<string>(), Is.EqualTo(uploadType));
            Assert.That(note.NoteId, Is.EqualTo(7));
            Assert.That(note.UploadType, Is.EqualTo("received"));
            Assert.That(note.CustomTypes[0].NoteCustomTypeId, Is.EqualTo(5));
        }

        [TestCase(false, null, "text")]
        [TestCase(true, null, "text")]
        [TestCase(false, "fixture-route", null)]
        [TestCase(true, "fixture-route", null)]
        public async Task UploadTypeDoesNotReplaceRequiredFields(bool asynchronous, string routeId, string text)
        {
            var manager = new NotesManagerV5("fixture");
            var request = new NoteStoreRequest { RouteId = routeId, StrNoteContents = text, UploadType = "dropoff" };
            if (asynchronous)
            {
                var result = await manager.CreateNoteAsync(request);
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(manager.CreateNote(request, out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            Assert.That(_handler.Requests, Is.Zero);
        }

        private sealed class NoteHandler : HttpMessageHandler
        {
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public JObject Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                const string response = "{\"note_id\":7,\"upload_type\":\"received\",\"custom_types\":[{\"note_custom_type_id\":5}]}";
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(response)))
                };
            }
        }
    }
}