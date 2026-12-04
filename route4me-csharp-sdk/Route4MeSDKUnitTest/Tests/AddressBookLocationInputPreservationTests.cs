using System;
using System.Collections;
using System.Collections.Specialized;
using System.Net;
using System.Net.Http;
using System.Reflection;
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
    public class AddressBookLocationInputPreservationTests
    {
        private static readonly string Origin = new Uri(R4MEInfrastructureSettings.AddressBook).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private LookupHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new LookupHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[Origin];
                _cachedClients.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[Origin];
                _cachedClients.Remove(Origin);
                if (_previousClient != null) _cachedClients.Add(Origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }

            _handler.Dispose();
        }

        [TestCase(false, null, false, TestName = "SyncNullIdSuccess")]
        [TestCase(true, null, false, TestName = "AsyncNullIdSuccess")]
        [TestCase(false, null, true, TestName = "SyncNullIdFailure")]
        [TestCase(true, null, true, TestName = "AsyncNullIdFailure")]
        [TestCase(false, "", false, TestName = "SyncEmptyIdSuccess")]
        [TestCase(true, "", false, TestName = "AsyncEmptyIdSuccess")]
        [TestCase(false, "", true, TestName = "SyncEmptyIdFailure")]
        [TestCase(true, "", true, TestName = "AsyncEmptyIdFailure")]
        [TestCase(false, "123", false, TestName = "SyncSingleIdSuccess")]
        [TestCase(true, "123", false, TestName = "AsyncSingleIdSuccess")]
        [TestCase(false, "123", true, TestName = "SyncSingleIdFailure")]
        [TestCase(true, "123", true, TestName = "AsyncSingleIdFailure")]
        [TestCase(false, "123,123", false, TestName = "SyncDuplicateIdsSuccess")]
        [TestCase(true, "123,123", false, TestName = "AsyncDuplicateIdsSuccess")]
        [TestCase(false, "123,123", true, TestName = "SyncDuplicateIdsFailure")]
        [TestCase(true, "123,123", true, TestName = "AsyncDuplicateIdsFailure")]
        [TestCase(false, "123,456", false, TestName = "SyncMultipleIdsSuccess")]
        [TestCase(true, "123,456", false, TestName = "AsyncMultipleIdsSuccess")]
        [TestCase(false, "123,456", true, TestName = "SyncMultipleIdsFailure")]
        [TestCase(true, "123,456", true, TestName = "AsyncMultipleIdsFailure")]
        [TestCase(false, "a&b /%+雪", false, TestName = "SyncRawIdSuccess")]
        [TestCase(true, "a&b /%+雪", false, TestName = "AsyncRawIdSuccess")]
        [TestCase(false, "a&b /%+雪", true, TestName = "SyncRawIdFailure")]
        [TestCase(true, "a&b /%+雪", true, TestName = "AsyncRawIdFailure")]
        public async Task LookupPreservesCallerAndLegacyQuery(bool asynchronous, string addressId, bool fail)
        {
            var parameters = CreateParameters(addressId);
            var callerCollection = parameters.ParametersCollection;
            var before = parameters.Serialize("unused");
            var collectionBefore = new NameValueCollection(callerCollection);
            var expandedId = addressId == null || addressId.Contains(",") ? addressId : addressId + "," + addressId;
            var legacyParameters = CreateParameters(expandedId);
            var expectedUri = new Uri(R4MEInfrastructureSettings.AddressBook + legacyParameters.Serialize("unused"));
            string idDuringRequest = null;
            string queryDuringRequest = null;
            NameValueCollection collectionDuringRequest = null;
            _handler.ObserveCaller = () =>
            {
                idDuringRequest = parameters.AddressId;
                queryDuringRequest = parameters.Serialize("unused");
                collectionDuringRequest = parameters.ParametersCollection;
            };
            _handler.Fail = fail;
            var manager = new Route4MeManager("unused");
            AddressBookContact[] contacts;
            uint total;
            string error;
            if (asynchronous)
            {
                var response = await manager.GetAddressBookLocationAsync(parameters);
                contacts = response.Item1;
                total = response.Item2;
                error = response.Item3;
            }
            else
            {
                contacts = manager.GetAddressBookLocation(parameters, out total, out error);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.HasContent, Is.False);
            Assert.That(_handler.Uri.AbsoluteUri, Is.EqualTo(expectedUri.AbsoluteUri));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.GetValues("address_id"), Is.EqualTo(expandedId == null
                ? new[] { "custom-id" } : new[] { "custom-id", expandedId }));
            Assert.That(query.GetValues("custom"), Is.EqualTo(new[] { "first & value", "second/value" }));
            Assert.That(query.GetValues("limit"), Is.EqualTo(new[] { "custom-limit", "5" }));
            if (fail)
            {
                Assert.That(contacts, Is.Null);
                Assert.That(total, Is.Zero);
                Assert.That(error, Does.Contain("400"));
            }
            else
            {
                Assert.That(error, Is.Empty);
                Assert.That(total, Is.EqualTo(1));
                Assert.That(contacts, Has.Length.EqualTo(1));
                Assert.That(contacts[0].AddressId, Is.EqualTo(123));
            }

            Assert.Multiple(() =>
            {
                Assert.That(idDuringRequest, Is.EqualTo(addressId), "Caller ID during request");
                Assert.That(queryDuringRequest, Is.EqualTo(before), "Caller query during request");
                Assert.That(parameters.AddressId, Is.EqualTo(addressId), "Caller ID after request");
                Assert.That(parameters.Serialize("unused"), Is.EqualTo(before), "Caller query after request");
                Assert.That(collectionDuringRequest, Is.SameAs(callerCollection));
                Assert.That(parameters.ParametersCollection, Is.SameAs(callerCollection));
                Assert.That(callerCollection.AllKeys, Is.EqualTo(collectionBefore.AllKeys));
                foreach (var key in collectionBefore.AllKeys)
                    Assert.That(callerCollection.GetValues(key), Is.EqualTo(collectionBefore.GetValues(key)));
            });
        }

        private static AddressBookParameters CreateParameters(string addressId)
        {
#pragma warning disable CS0618 // Preserve the legacy query field along with the supported fields.
            var parameters = new AddressBookParameters
            {
                AddressId = addressId,
                Limit = 5,
                Offset = 2,
                Start = 3,
                Query = "Café & location",
                Fields = "address_id,address_1",
                Display = "all"
            };
#pragma warning restore CS0618
            parameters.ParametersCollection.Add("custom", "first & value");
            parameters.ParametersCollection.Add("address_id", "custom-id");
            parameters.ParametersCollection.Add("custom", "second/value");
            parameters.ParametersCollection.Add("limit", "custom-limit");
            parameters.ParametersCollection.Add("empty", string.Empty);
            return parameters;
        }

        private sealed class LookupHandler : HttpMessageHandler
        {
            public Action ObserveCaller { get; set; }
            public bool Fail { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                HasContent = request.Content != null;
                ObserveCaller();
                return Task.FromResult(new HttpResponseMessage(Fail ? HttpStatusCode.BadRequest : HttpStatusCode.OK)
                {
                    Content = new StringContent(Fail ? "lookup rejected" : "{\"results\":[{\"address_id\":123}],\"total\":1}"),
                    RequestMessage = request
                });
            }
        }
    }
}