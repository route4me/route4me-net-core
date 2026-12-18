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

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class WholeRouteUpdateSafetyTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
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

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        public async Task MetadataOnlyUpdatesDoNotSendAddresses(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses = scenario < 8 ? null : Array.Empty<Address>();
            if (scenario % 4 < 2) initial.Addresses = null;
            if (scenario % 8 < 4) modified.Parameters.RouteName = "changed";
            else modified.ApprovedForExecution = true;
            var name = scenario % 8 < 4 ? "changed" : "original";
            _handler.Replies.Enqueue(new Reply("{\"route_id\":\"fixture-route\",\"parameters\":{\"route_name\":\"" + name + "\"},\"approved_for_execution\":true}"));
            var result = await Read(scenario % 2 != 0, modified, initial);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(result.Item1.Addresses, Is.Null);
            if (scenario < 8) Assert.That(modified.Addresses, Is.Null);
            else Assert.That(modified.Addresses, Is.Empty);
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
            var expected = scenario % 8 < 4
                ? new JObject { ["parameters"] = new JObject { ["route_name"] = "changed" } }
                : new JObject { ["approved_for_execution"] = true };
            Assert.That(JToken.DeepEquals(_handler.Requests[0].Body, expected), Is.True);
            Assert.That(_handler.Requests[0].Uri.AbsolutePath, Is.EqualTo("/api.v4/route.php"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task MissingOrEmptyUnchangedCollectionsSendNoRequest(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses = scenario < 4 ? null : Array.Empty<Address>();
            initial.Addresses = scenario % 4 < 2 ? null : Array.Empty<Address>();
            var result = await Read(scenario % 2 != 0, modified, initial);
            Assert.That(result.Item1, Is.SameAs(initial));
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(_handler.Requests, Is.Empty);
            if (scenario < 4) Assert.That(modified.Addresses, Is.Null);
            else Assert.That(modified.Addresses, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RequestedAddressChangesRequireASnapshot(bool asynchronous)
        {
            var initial = MakeRoute();
            initial.Addresses = null;
            var modified = MakeRoute();
            modified.Parameters.RouteName = "changed";
            modified.ApprovedForExecution = true;
            modified.Addresses[0].AddressString = "changed";
            var result = await Read(asynchronous, modified, initial);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Does.Contain("address").IgnoreCase);
            Assert.That(_handler.Requests, Is.Empty);
            Assert.That(initial.Addresses, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task MissingRouteInputsReturnErrors(int scenario)
        {
            var result = await Read(scenario % 2 != 0, scenario < 2 ? null : MakeRoute(), scenario < 2 ? MakeRoute() : null);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            if (scenario >= 2) Assert.That(result.Item2, Is.EqualTo("An initial route should be specified"));
            Assert.That(_handler.Requests, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task MissingResponseSnapshotStopsFurtherWrites(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses[0].AddressString = "changed";
            modified.Parameters.RouteName = "changed";
            if (scenario < 2) modified.ApprovedForExecution = true;
            else if (scenario < 4) modified.Addresses[0].SequenceNo = 9;
            _handler.Replies.Enqueue(new Reply("{\"route_id\":\"fixture-route\",\"parameters\":{\"route_name\":\"changed\"}}"));
            var result = await Read(scenario % 2 != 0, modified, initial);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Does.Contain("address").IgnoreCase);
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
            Assert.That(_handler.Requests[0].Uri.AbsolutePath, Is.EqualTo("/api.v4/route.php"));
            var firstField = scenario < 2 ? "approved_for_execution" : scenario < 4 ? "addresses" : "parameters";
            Assert.That(_handler.Requests[0].Body[firstField], Is.Not.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task FailedMetadataWritesDoNotReturnSuccess(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses = null;
            if (scenario < 4) modified.ApprovedForExecution = true;
            else modified.Parameters.RouteName = "changed";
            var rejected = scenario % 4 >= 2;
            _handler.Replies.Enqueue(new Reply(rejected ? "{\"errors\":[\"fixture failure\"]}" : "null", rejected ? HttpStatusCode.BadRequest : HttpStatusCode.OK));
            var result = await Read(scenario % 2 != 0, modified, initial);
            if (scenario >= 4 && scenario % 2 != 0)
            {
                Assert.That(result, Is.Null, "The async parameter-write failure keeps its legacy null tuple.");
                Assert.That(_handler.Requests.Count, Is.EqualTo(1));
                return;
            }
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Item1, Is.Null);
            if (rejected) Assert.That(result.Item2, Does.Contain("fixture failure"));
            else Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task FailedAddressWritePreservesErrorAndStopsNotes(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses[0].AddressString = "first changed";
            modified.Addresses[1].AddressString = "second changed";
            modified.Addresses[0].Notes = new[] { new AddressNote { NoteId = -1, Contents = "fixture note" } };
            var shape = scenario / 2;
            _handler.Replies.Enqueue(new Reply(shape == 0 ? "{\"errors\":[\"fixture failure\"]}" : shape == 1 ? "null" : "{", shape == 0 ? HttpStatusCode.BadRequest : HttpStatusCode.OK));
            var result = await Read(scenario % 2 != 0, modified, initial);
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Item1, Is.Null);
            if (shape == 0) Assert.That(result.Item2, Does.Contain("fixture failure"));
            else if (shape == 1) Assert.That(result.Item2, Is.Null.Or.Empty);
            else Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
            Assert.That(_handler.Requests[0].Uri.AbsolutePath, Is.EqualTo("/api.v4/address.php"));
            Assert.That(initial.Addresses[0].AddressString, Is.EqualTo("first"));
            Assert.That(modified.Addresses[0].Notes[0].NoteId, Is.EqualTo(-1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SuccessfulAddressWritesRetainSequenceAndDepot(bool asynchronous)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses[0].AddressString = "first changed";
            modified.Addresses[1].AddressString = "second changed";
            _handler.Replies.Enqueue(new Reply("{\"route_destination_id\":42,\"address\":\"first changed\"}"));
            _handler.Replies.Enqueue(new Reply("{\"route_destination_id\":43,\"address\":\"second changed\"}"));
            var result = await Read(asynchronous, modified, initial);
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(result.Item1.Addresses[0].AddressString, Is.EqualTo("first changed"));
            Assert.That(result.Item1.Addresses[0].SequenceNo, Is.EqualTo(1));
            Assert.That(result.Item1.Addresses[0].IsDepot, Is.True);
            Assert.That(result.Item1.Addresses[1].AddressString, Is.EqualTo("second changed"));
            Assert.That(result.Item1.Addresses[1].SequenceNo, Is.EqualTo(2));
            Assert.That(result.Item1.Addresses[1].IsDepot, Is.False);
            Assert.That(_handler.Requests.Count, Is.EqualTo(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExistingDuplicateRemovalIsPreserved(bool asynchronous)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            initial.Addresses[1].RouteDestinationId = 42;
            modified.Addresses[1].RouteDestinationId = 42;
            var result = await Read(asynchronous, modified, initial);
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(result.Item1.Addresses.Length, Is.EqualTo(1));
            Assert.That(result.Item1.Addresses[0].AddressString, Is.EqualTo("first"));
            Assert.That(_handler.Requests, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptySnapshotKeepsExistingNoMatchBehavior(bool asynchronous)
        {
            var initial = MakeRoute();
            initial.Addresses = Array.Empty<Address>();
            var modified = MakeRoute();
            var result = await Read(asynchronous, modified, initial);
            Assert.That(result.Item1, Is.SameAs(initial));
            Assert.That(result.Item1.Addresses, Is.Empty);
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(_handler.Requests, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EmptyRequestedCollectionDoesNotDeleteExistingAddresses(bool asynchronous)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            modified.Addresses = Array.Empty<Address>();
            var result = await Read(asynchronous, modified, initial);
            Assert.That(result.Item1, Is.SameAs(initial));
            Assert.That(result.Item1.Addresses.Length, Is.EqualTo(2));
            Assert.That(result.Item2, Is.Null.Or.Empty);
            Assert.That(_handler.Requests, Is.Empty);
        }
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task LegacyParameterFailureContract(int scenario)
        {
            var initial = MakeRoute();
            var modified = MakeRoute();
            if (scenario >= 4)
            {
                initial.Addresses = Array.Empty<Address>();
                modified.Addresses = Array.Empty<Address>();
            }
            modified.Parameters.RouteName = "changed";
            var rejected = scenario % 4 >= 2;
            _handler.Replies.Enqueue(new Reply(rejected ? "{\"errors\":[\"fixture failure\"]}" : "null", rejected ? HttpStatusCode.BadRequest : HttpStatusCode.OK));
            var result = await Read(scenario % 2 != 0, modified, initial);
            if (scenario % 2 != 0) Assert.That(result, Is.Null);
            else
            {
                Assert.That(result.Item1, Is.Null);
                if (rejected) Assert.That(result.Item2, Does.Contain("fixture failure"));
                else Assert.That(result.Item2, Is.Null.Or.Empty);
            }
            Assert.That(_handler.Requests.Count, Is.EqualTo(1));
            Assert.That(_handler.Requests[0].Uri.AbsolutePath, Is.EqualTo("/api.v4/route.php"));
            Assert.That(JToken.DeepEquals(_handler.Requests[0].Body,
                new JObject { ["parameters"] = new JObject { ["route_name"] = "changed" } }), Is.True);
        }
        private static DataObjectRoute MakeRoute()
        {
            return new DataObjectRoute
            {
                RouteId = "fixture-route",
                Parameters = new RouteParameters { RouteName = "original" },
                Addresses = new[]
                {
                    new Address { RouteDestinationId = 42, AddressString = "first", SequenceNo = 1, IsDepot = true },
                    new Address { RouteDestinationId = 43, AddressString = "second", SequenceNo = 2, IsDepot = false }
                }
            };
        }

        private static async Task<Tuple<DataObjectRoute, string>> Read(bool asynchronous, DataObjectRoute modified, DataObjectRoute initial)
        {
            var manager = new Route4MeManager(string.Empty);
            if (asynchronous) return await manager.UpdateRouteAsync(modified, initial);
            var result = manager.UpdateRoute(modified, initial, out var error);
            return Tuple.Create(result, error);
        }

        private sealed class RequestRecord
        {
            public Uri Uri { get; set; }
            public JObject Body { get; set; }
        }

        private sealed class Reply
        {
            public Reply(string body, HttpStatusCode status = HttpStatusCode.OK)
            {
                Body = body;
                Status = status;
            }

            public string Body { get; }
            public HttpStatusCode Status { get; }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public Queue<Reply> Replies { get; } = new Queue<Reply>();
            public List<RequestRecord> Requests { get; } = new List<RequestRecord>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var body = request.Content == null ? "{}" : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                Requests.Add(new RequestRecord { Uri = request.RequestUri, Body = JObject.Parse(body) });
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Put));
                Assert.That(request.Headers.Authorization, Is.Null);
                Assert.That(request.RequestUri.Query, Does.Not.Contain("api_key"));
                if (Replies.Count == 0) throw new InvalidOperationException("Unexpected extra fixture request.");
                var reply = Replies.Dequeue();
                return new HttpResponseMessage(reply.Status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(reply.Body))),
                    RequestMessage = request
                };
            }
        }
    }
}