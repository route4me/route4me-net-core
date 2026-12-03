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

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ResourceCleanupTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private CleanupResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CleanupResponseHandler();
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
                if (_previousClient != null) _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false, false, false, TestName = "SyncSimpleNoteReleasesAttachmentOnSuccess")]
        [TestCase(true, false, false, TestName = "AsyncSimpleNoteReleasesAttachmentOnSuccess")]
        [TestCase(false, true, false, TestName = "SyncComplexNoteReleasesAttachmentOnSuccess")]
        [TestCase(true, true, false, TestName = "AsyncComplexNoteReleasesAttachmentOnSuccess")]
        [TestCase(false, false, true, TestName = "SyncSimpleNoteReleasesAttachmentOnException")]
        [TestCase(true, false, true, TestName = "AsyncSimpleNoteReleasesAttachmentOnException")]
        [TestCase(false, true, true, TestName = "SyncComplexNoteReleasesAttachmentOnException")]
        [TestCase(true, true, true, TestName = "AsyncComplexNoteReleasesAttachmentOnException")]
        public async Task NotesReleaseAttachments(bool asynchronous, bool complex, bool failSerialization)
        {
            var path = Path.GetTempFileName();
            File.WriteAllText(path, "fixture attachment");
            try
            {
                var parameters = new NoteParameters
                {
                    RouteId = "fixture-route",
                    AddressId = 42,
                    ActivityType = "unclassified",
                    StrNoteContents = "fixture note",
                    StrFileName = path
                };
                // Force a query-serialization exception after the attachment has been opened.
                // This exercises cleanup independently of optional note-text behavior.
                if (failSerialization) parameters.ParametersCollection = null;
                var manager = new Route4MeManager("unused");
                if (failSerialization)
                {
                    Assert.ThrowsAsync<ArgumentNullException>(async () =>
                        await SendNote(manager, parameters, path, asynchronous, complex));
                    Assert.That(_handler.Requests, Is.Empty);
                }
                else
                {
                    var result = await SendNote(manager, parameters, path, asynchronous, complex);
                    Assert.That(result.Item2, Is.Empty);
                    Assert.That(result.Item1.NoteId, Is.EqualTo(42));
                    Assert.That(_handler.Requests, Has.Count.EqualTo(1));
                    Assert.That(_handler.NoteBody, Does.Contain("fixture attachment"));
                    Assert.That(_handler.NoteBody, Does.Contain("fixture note"));
                }

                using (var reopened = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.That(reopened.Length, Is.GreaterThan(0));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static async Task<Tuple<AddressNote, string>> SendNote(Route4MeManager manager,
            NoteParameters parameters, string path, bool asynchronous, bool complex)
        {
            if (asynchronous)
                return complex
                    ? await manager.AddAddressNoteAsync(parameters)
                    : await manager.AddAddressNoteAsync(parameters, "fixture note", path);
            string error;
            var note = complex
                ? manager.AddAddressNote(parameters, out error)
                : manager.AddAddressNote(parameters, "fixture note", path, out error);
            return Tuple.Create(note, error);
        }

        [TestCase(false, "success", TestName = "SyncSearchRemovesGroupAfterResults")]
        [TestCase(true, "success", TestName = "AsyncSearchRemovesGroupAfterResults")]
        [TestCase(false, "empty", TestName = "SyncSearchRemovesGroupAfterEmptyResults")]
        [TestCase(true, "empty", TestName = "AsyncSearchRemovesGroupAfterEmptyResults")]
        [TestCase(false, "query-failure", TestName = "SyncSearchPreservesErrorAndRemovesGroup")]
        [TestCase(true, "query-failure", TestName = "AsyncSearchPreservesErrorAndRemovesGroup")]
        [TestCase(false, "parse-failure", TestName = "SyncSearchRemovesGroupAfterParsingException")]
        [TestCase(true, "parse-failure", TestName = "AsyncSearchRemovesGroupAfterParsingException")]
        [TestCase(false, "create-failure", TestName = "SyncSearchSkipsCleanupWhenCreationFails")]
        [TestCase(true, "create-failure", TestName = "AsyncSearchSkipsCleanupWhenCreationFails")]
        public async Task SearchesCleanUpCreatedGroups(bool asynchronous, string scenario)
        {
            _handler.Scenario = scenario;
            var manager = new Route4MeManager("unused");
            if (scenario == "parse-failure")
            {
                Assert.ThrowsAsync<IndexOutOfRangeException>(async () => await Search(manager, asynchronous));
            }
            else
            {
                var response = await Search(manager, asynchronous);
                if (scenario == "success")
                    Assert.That(response.Item1, Is.EqualTo(new long[] { 42, 43 }));
                else
                    Assert.That(response.Item1, Is.Null);

                if (scenario.EndsWith("failure"))
                    Assert.That(response.Item2, Does.Contain("fixture " + scenario));
                else
                    Assert.That(response.Item2, Is.Empty);
            }

            if (scenario == "create-failure")
            {
                Assert.That(_handler.Requests, Is.EqualTo(new[] { "create" }));
            }
            else
            {
                Assert.That(_handler.Requests, Is.EqualTo(new[] { "create", "query", "delete" }));
                Assert.That(_handler.DeleteBody, Does.Contain("fixture-group"));
            }
        }

        private static async Task<Tuple<long[], string>> Search(Route4MeManager manager, bool asynchronous)
        {
            if (asynchronous)
                return await manager.GetAddressBookContactsByCustomFieldAsync("fixture-field", new[] { "fixture-value" });
            var ids = manager.GetAddressBookContactsByCustomField("fixture-field", new[] { "fixture-value" }, out var error);
            return Tuple.Create(ids, error);
        }

        private sealed class CleanupResponseHandler : HttpMessageHandler
        {
            public string Scenario { get; set; } = "success";
            public List<string> Requests { get; } = new List<string>();
            public string NoteBody { get; private set; }
            public string DeleteBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                string responseBody;
                var endpoint = request.RequestUri.GetLeftPart(UriPartial.Path);
                if (endpoint == R4MEInfrastructureSettings.AddRouteNotesHost)
                {
                    Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
                    Requests.Add("note");
                    NoteBody = await request.Content.ReadAsStringAsync();
                    responseBody = "{\"status\":true,\"note\":{\"note_id\":42}}";
                }
                else if (endpoint == R4MEInfrastructureSettings.AddressBookGroup && request.Method == HttpMethod.Delete)
                {
                    Requests.Add("delete");
                    DeleteBody = await request.Content.ReadAsStringAsync();
                    responseBody = "{\"status\":true}";
                }
                else if (endpoint == R4MEInfrastructureSettings.AddressBookGroup && request.Method == HttpMethod.Post)
                {
                    Requests.Add("create");
                    if (Scenario == "create-failure") throw new InvalidOperationException("fixture create-failure");
                    responseBody = "{\"group_id\":\"fixture-group\"}";
                }
                else if (endpoint == R4MEInfrastructureSettings.AddressBookGroupSearch && request.Method == HttpMethod.Post)
                {
                    Requests.Add("query");
                    if (Scenario == "query-failure") throw new InvalidOperationException("fixture query-failure");
                    responseBody = Scenario == "empty" ? "{\"results\":[]}"
                        : Scenario == "parse-failure" ? "{\"results\":[[]]}"
                        : "{\"results\":[[42],[43]]}";
                }
                else
                {
                    throw new InvalidOperationException("Unexpected request to the in-memory handler.");
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(responseBody))),
                    RequestMessage = request
                };
            }
        }
    }
}