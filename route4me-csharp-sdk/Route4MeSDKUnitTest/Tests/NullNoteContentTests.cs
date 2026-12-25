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
    public class NullNoteContentTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[R4MEInfrastructureSettings.MainHost];
                _cache.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[R4MEInfrastructureSettings.MainHost];
                _cache.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null) _cache.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task ComplexNotePreservesOptionalFields(bool useAsync, bool populated)
        {
            var attachment = Path.GetTempFileName();
            try
            {
                File.WriteAllText(attachment, "fixture attachment");
                var parameters = new NoteParameters
                {
                    RouteId = "fixture-route",
                    AddressId = 123,
                    ActivityType = populated ? "ANY_FILE" : null,
                    StrNoteContents = populated ? "Fixture note & text" : null,
                    StrFileName = attachment,
                    CustomNoteTypes = new Dictionary<string, string>
                    {
                        { "custom_note_type[123]", populated ? "Fixture custom value" : null }
                    }
                };
                var manager = new Route4MeManager("unused");
                AddressNote response;
                if (useAsync)
                {
                    var result = await manager.AddAddressNoteAsync(parameters);
                    Assert.That(result.Item2, Is.Empty);
                    response = result.Item1;
                }
                else
                {
                    response = manager.AddAddressNote(parameters, out var error);
                    Assert.That(error, Is.Empty);
                }

                AssertNoteRequest(response);
                Assert.That(_handler.IsMultipart, Is.True);
                Assert.That(_handler.Fields, Has.Count.EqualTo(4));
                Assert.That(_handler.Fields["strUpdateType"], Is.EqualTo(parameters.ActivityType ?? string.Empty));
                Assert.That(_handler.Fields["strNoteContents"], Is.EqualTo(parameters.StrNoteContents ?? string.Empty));
                Assert.That(_handler.Fields["custom_note_type[123]"], Is.EqualTo(populated ? "Fixture custom value" : string.Empty));
                Assert.That(_handler.Fields["strFilename"], Is.EqualTo("fixture attachment"));
                Assert.That(_handler.AttachmentName, Is.EqualTo(Path.GetFileName(attachment)));
            }
            finally
            {
                File.Delete(attachment);
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task ExplicitNoteAcceptsNullText(bool useAsync, bool withAttachment)
        {
            var attachment = withAttachment ? Path.GetTempFileName() : null;
            try
            {
                if (attachment != null) File.WriteAllText(attachment, "fixture attachment");
                var parameters = new NoteParameters { RouteId = "fixture-route", AddressId = 123 };
                var manager = new Route4MeManager("unused");
                AddressNote response;
                if (useAsync)
                {
                    var result = await manager.AddAddressNoteAsync(parameters, null, attachment);
                    Assert.That(result.Item2, Is.Empty);
                    response = result.Item1;
                }
                else
                {
                    response = manager.AddAddressNote(parameters, null, attachment, out var error);
                    Assert.That(error, Is.Empty);
                }

                AssertNoteRequest(response);
                Assert.That(_handler.IsMultipart, Is.EqualTo(withAttachment));
                Assert.That(_handler.Fields, Has.Count.EqualTo(withAttachment ? 3 : 2));
                Assert.That(_handler.Fields["strUpdateType"], Is.EqualTo("unclassified"));
                Assert.That(_handler.Fields["strNoteContents"], Is.Empty);
                if (withAttachment)
                {
                    Assert.That(_handler.Fields["strFilename"], Is.EqualTo("fixture attachment"));
                    Assert.That(_handler.AttachmentName, Is.EqualTo(Path.GetFileName(attachment)));
                }
            }
            finally
            {
                if (attachment != null) File.Delete(attachment);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MergeRoutesAlreadyEncodesNullFormValues(bool useAsync)
        {
            _handler.ResponseBody = "{\"status\":true}";
            var parameters = new MergeRoutesQuery { RouteIds = null, DepotAddress = null };
            var manager = new Route4MeManager("unused");
            if (useAsync)
            {
                var result = await manager.MergeRoutesAsync(parameters);
                Assert.That(result.Item1, Is.True);
                Assert.That(result.Item2, Is.Empty);
            }
            else
            {
                Assert.That(manager.MergeRoutes(parameters, out var error), Is.True);
                Assert.That(error, Is.Empty);
            }

            AssertPostRequest(R4MEInfrastructureSettings.MergeRoutes);
            Assert.That(_handler.IsMultipart, Is.False);
            Assert.That(_handler.Fields, Has.Count.EqualTo(5));
            Assert.That(_handler.Fields["route_ids"], Is.Empty);
            Assert.That(_handler.Fields["depot_address"], Is.Empty);
            Assert.That(_handler.Fields["remove_origin"], Is.EqualTo("False"));
            Assert.That(_handler.Fields["depot_lat"], Is.EqualTo("0"));
            Assert.That(_handler.Fields["depot_lng"], Is.EqualTo("0"));
        }

        private void AssertNoteRequest(AddressNote response)
        {
            AssertPostRequest(R4MEInfrastructureSettings.AddRouteNotesHost);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["route_id"], Is.EqualTo("fixture-route"));
            Assert.That(query["address_id"], Is.EqualTo("123"));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.NoteId, Is.EqualTo(991));
        }

        private void AssertPostRequest(string endpoint)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
            Assert.That(HttpUtility.ParseQueryString(_handler.Uri.Query)["api_key"], Is.EqualTo("unused"));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; } = "{\"status\":true,\"note\":{\"note_id\":991}}";
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool IsMultipart { get; private set; }
            public string AttachmentName { get; private set; }
            public Dictionary<string, string> Fields { get; } = new Dictionary<string, string>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                if (request.Content is MultipartFormDataContent multipart)
                {
                    IsMultipart = true;
                    foreach (var part in multipart)
                    {
                        var disposition = part.Headers.ContentDisposition;
                        Fields.Add(disposition.Name.Trim('"'), await part.ReadAsStringAsync().ConfigureAwait(false));
                        if (disposition.FileName != null) AttachmentName = disposition.FileName.Trim('"');
                    }
                }
                else
                {
                    var form = HttpUtility.ParseQueryString(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                    foreach (var key in form.AllKeys) Fields.Add(key, form[key]);
                }
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
            }
        }
    }
}