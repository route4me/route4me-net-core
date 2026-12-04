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

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class CustomNoteTypeDefinitionTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.CustomNoteTypeDefinitions).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private DefinitionHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new DefinitionHandler();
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

        [TestCase(false)]
        [TestCase(true)]
        public async Task ListReadsTheBareDefinitionArray(bool asynchronous)
        {
            _handler.Response = "[{\"note_custom_type_id\":17,\"note_custom_type\":\"Delivery\",\"root_owner_member_id\":23,\"note_custom_type_values\":[\"one\",\"two\"]},{}]";
            var list = await List(asynchronous);
            Assert.That(list.Length, Is.EqualTo(2));
            Assert.That(list[0].NoteCustomTypeId, Is.EqualTo(17));
            Assert.That(list[0].NoteCustomType, Is.EqualTo("Delivery"));
            Assert.That(list[0].RootOwnerMemberId, Is.EqualTo(23));
            Assert.That(list[0].NoteCustomTypeValues, Is.EqualTo(new[] { "one", "two" }));
            Assert.That(list[1].NoteCustomTypeId, Is.Null);
            Assert.That(list[1].NoteCustomTypeValues, Is.Null);
            AssertRequest(HttpMethod.Get);
            Assert.That(_handler.Body, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptyListRemainsEmpty(bool asynchronous)
        {
            _handler.Response = "[]";
            Assert.That(await List(asynchronous), Is.Empty);
            AssertRequest(HttpMethod.Get);
        }

        private async Task<NoteCustomTypeResource[]> List(bool asynchronous)
        {
            var manager = new NotesManagerV5("fixture");
            if (asynchronous)
            {
                var result = await manager.GetCustomNoteTypeDefinitionsAsync();
                Assert.That(result.Item2, Is.Null);
                return result.Item1;
            }

            var list = manager.GetCustomNoteTypeDefinitions(out var error);
            Assert.That(error, Is.Null);
            return list;
        }

        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(false, 2)]
        [TestCase(true, 2)]
        public async Task CreateReadsReportedCountAndPostsOnlyTheDefinition(bool asynchronous, int affected)
        {
            _handler.Response = "{\"result\":\"accepted\",\"affected\":" + affected + "}";
            var result = await Create(asynchronous);
            Assert.That(result.Result, Is.EqualTo("accepted"));
            Assert.That(result.Affected, Is.EqualTo(affected));
            Assert.That(result.Type, Is.Null);
            Assert.That(result.Values, Is.Null);
            AssertRequest(HttpMethod.Post);
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(JToken.DeepEquals(_handler.Body, JObject.Parse("{\"type\":\"Delivery\",\"values\":[\"café\",\"two\"]}")), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CreateReadsAnEchoWithoutInventingACount(bool asynchronous)
        {
            _handler.Response = "{\"type\":\"Delivery\",\"values\":[]}";
            var result = await Create(asynchronous);
            Assert.That(result.Type, Is.EqualTo("Delivery"));
            Assert.That(result.Values, Is.Empty);
            Assert.That(result.Affected, Is.Null);
            Assert.That(result.Result, Is.Null);
            AssertRequest(HttpMethod.Post);
        }

        private async Task<CustomNoteTypeCreateResult> Create(bool asynchronous)
        {
            var manager = new NotesManagerV5("fixture");
            var values = new[] { "café", "two" };
            if (asynchronous)
            {
                var result = await manager.CreateCustomNoteTypeDefinitionAsync("Delivery", values);
                Assert.That(result.Item2, Is.Null);
                return result.Item1;
            }

            var created = manager.CreateCustomNoteTypeDefinition("Delivery", values, out var error);
            Assert.That(error, Is.Null);
            return created;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RejectedCreateReturnsTheServiceError(bool asynchronous)
        {
            _handler.Status = HttpStatusCode.NotAcceptable;
            _handler.Response = "{\"result\":\"failed\",\"affected\":0}";
            var manager = new NotesManagerV5("fixture");
            if (asynchronous)
            {
                var response = await manager.CreateCustomNoteTypeDefinitionAsync("Delivery", new string[0]);
                Assert.That(response.Item1, Is.Null);
                Assert.That(response.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(manager.CreateCustomNoteTypeDefinition("Delivery", new string[0], out var error), Is.Null);
                Assert.That(error.Status, Is.False);
            }
            AssertRequest(HttpMethod.Post);
        }

        private void AssertRequest(HttpMethod method)
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(method));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/custom-note-type"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
        }

        private sealed class DefinitionHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string Response { get; set; }
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public JObject Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                if (request.Content != null)
                {
                    MediaType = request.Content.Headers.ContentType?.MediaType;
                    Body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
                return new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Response)))
                };
            }
        }
    }
}