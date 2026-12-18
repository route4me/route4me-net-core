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
using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AddressSearchDisplayTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private SearchResponseHandler _handler;

        [SetUp]
        public void InstallInMemoryTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new SearchResponseHandler();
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

        [TestCase(false, "routed", TestName = "SyncSearchForwardsRoutedDisplay")]
        [TestCase(true, "routed", TestName = "AsyncSearchForwardsRoutedDisplay")]
        [TestCase(false, "unrouted", TestName = "SyncSearchForwardsUnroutedDisplay")]
        [TestCase(true, "unrouted", TestName = "AsyncSearchForwardsUnroutedDisplay")]
        [TestCase(false, "all", TestName = "SyncSearchForwardsAllDisplay")]
        [TestCase(true, "all", TestName = "AsyncSearchForwardsAllDisplay")]
        [TestCase(false, null, TestName = "SyncSearchOmitsUnspecifiedDisplay")]
        [TestCase(true, null, TestName = "AsyncSearchOmitsUnspecifiedDisplay")]
        public async Task SearchPreservesDisplayAndOtherFilters(bool asynchronous, string display)
        {
            var parameters = new AddressBookParameters
            {
                AddressId = "42,43",
                Query = "A & B",
                Fields = "address_id",
                Offset = 2,
                Limit = 5,
                Display = display
            };
            var manager = new Route4MeManager("unused");
            SearchAddressBookLocationResponse result;
            List<AddressBookContact> contacts;
            if (asynchronous)
            {
                var response = await manager.SearchAddressBookLocationAsync(parameters);
                result = response.Item1;
                contacts = response.Item2;
                Assert.That(response.Item3, Is.Empty);
            }
            else
            {
                result = manager.SearchAddressBookLocation(parameters, out contacts, out var error);
                Assert.That(error, Is.Empty);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.AddressBook));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["display"], Is.EqualTo(display));
            Assert.That(query["address_id"], Is.EqualTo("42,43"));
            Assert.That(query["query"], Is.EqualTo("A & B"));
            Assert.That(query["fields"], Is.EqualTo("address_id"));
            Assert.That(query["offset"], Is.EqualTo("2"));
            Assert.That(query["limit"], Is.EqualTo("5"));
            Assert.That(parameters.Display, Is.EqualTo(display));
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Total, Is.EqualTo(0));
            Assert.That(contacts, Is.Empty);
        }

        private sealed class SearchResponseHandler : HttpMessageHandler
        {
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                        "{\"results\":[],\"total\":0,\"fields\":[\"address_id\"]}"))),
                    RequestMessage = request
                });
            }
        }
    }
}