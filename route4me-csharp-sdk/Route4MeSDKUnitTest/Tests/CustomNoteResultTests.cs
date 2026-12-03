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
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class CustomNoteResultTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private NoteResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new NoteResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null)
                    _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [Test]
        public async Task AsyncCustomNoteReturnsCreatedNote()
        {
            var result = await new Route4MeManager("unused").AddCustomNoteToRouteAsync(Parameters(), CustomNotes());

            AssertCreatedNote(result.Item1);
            Assert.That(result.Item2, Is.Empty);
            AssertRequest();
        }

        [Test]
        public void SyncCustomNoteStillReturnsCreatedNote()
        {
            var result = new Route4MeManager("unused").AddCustomNoteToRoute(Parameters(), CustomNotes(), out var error);

            AssertCreatedNote(result);
            Assert.That(error, Is.Empty);
            AssertRequest();
        }

        [Test]
        public async Task AsyncCustomNotePreservesRejectedStatus()
        {
            _handler.ResponseBody = "{\"status\":false}";
            var result = await new Route4MeManager("unused").AddCustomNoteToRouteAsync(Parameters(), CustomNotes());

            Assert.That(result.Item1, Is.EqualTo("Can not add custom note to the route"));
            Assert.That(result.Item2, Is.Empty);
            AssertRequest();
        }

        [Test]
        public async Task AsyncCustomNotePreservesHttpError()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ResponseBody = "{\"errors\":[\"not allowed\"]}";
            var result = await new Route4MeManager("unused").AddCustomNoteToRouteAsync(Parameters(), CustomNotes());

            Assert.That(result.Item1, Is.EqualTo("not allowed"));
            Assert.That(result.Item2, Is.EqualTo("not allowed"));
            AssertRequest();
        }

        private static NoteParameters Parameters()
        {
            return new NoteParameters { RouteId = "fixture-route", AddressId = 12 };
        }

        private static Dictionary<string, string> CustomNotes()
        {
            return new Dictionary<string, string> { { "delivery_status", "delivered & signed" } };
        }

        private static void AssertCreatedNote(object result)
        {
            Assert.That(result, Is.TypeOf<AddressNote>());
            var note = (AddressNote)result;
            Assert.That(note.NoteId, Is.EqualTo(42));
            Assert.That(note.RouteId, Is.EqualTo("fixture-route"));
            Assert.That(note.Contents, Is.EqualTo("arrived"));
        }

        private void AssertRequest()
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.AddRouteNotesHost));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["route_id"], Is.EqualTo("fixture-route"));
            Assert.That(query["address_id"], Is.EqualTo("12"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/x-www-form-urlencoded"));
            Assert.That(HttpUtility.ParseQueryString(_handler.Body)["delivery_status"], Is.EqualTo("delivered & signed"));
        }

        private sealed class NoteResponseHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{\"status\":true,\"note\":{\"note_id\":42,\"route_id\":\"fixture-route\",\"contents\":\"arrived\"}}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string MediaType { get; private set; }
            public string Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                MediaType = request.Content.Headers.ContentType?.MediaType;
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                return new HttpResponseMessage(Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}