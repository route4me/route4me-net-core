using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DepotResultsTests
    {
        private const string Origin = "https://wh.route4me.com";
        private const string Token = "synthetic-depot-token";
        private Func<HttpMessageHandler> _previousFactory;
        private int _previousRetries;
        private bool _previousCircuitBreaker;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            lock (_cacheLock)
            {
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
            }
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousRetries = Route4MeConfig.RetryCount;
            _previousCircuitBreaker = Route4MeConfig.EnableCircuitBreaker;
            Route4MeConfig.RetryCount = 0;
            Route4MeConfig.EnableCircuitBreaker = false;
            _handler = new CaptureHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
        }

        [TearDown]
        public void RestoreTransport()
        {
            try
            {
                lock (_cacheLock)
                {
                    var client = _cache[Origin];
                    _cache.Remove(Origin);
                    if (_previousClient != null) _cache[Origin] = _previousClient;
                    if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                }
                _handler.Dispose();
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                Route4MeConfig.RetryCount = _previousRetries;
                Route4MeConfig.EnableCircuitBreaker = _previousCircuitBreaker;
            }
        }

        // 0/1 call the manager synchronously/asynchronously; 2/3 call the facade.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ReturnsDepotFieldsAndOrder(int scenario)
        {
            var result = await ReadAsync(scenario);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Length, Is.EqualTo(2));
            Assert.That(result.Item1[0].AddressId, Is.EqualTo(4294967301L));
            Assert.That(result.Item1[0].AddressAlias, Is.EqualTo("Synthetic depot"));
            Assert.That(result.Item1[0].CachedLat, Is.Zero);
            Assert.That(result.Item1[0].CachedLng, Is.EqualTo(-12.25));
            Assert.That(result.Item1[1].AddressId, Is.EqualTo(7));
            Assert.That(result.Item1[1].AddressAlias, Is.EqualTo("Second depot"));
            Assert.That(result.Item3, Is.Null);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyArrayRemainsAnEmptyArray(int scenario)
        {
            _handler.Body = "[]";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1, Is.Empty);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item3, Is.Null);
            AssertRequest();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MalformedJsonIsReported(int scenario)
        {
            _handler.Body = "[{";
            AssertFailure(await ReadAsync(scenario));
            AssertRequest();
        }

        [Test]
        public async Task HttpFailureKeepsErrorMapping()
        {
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await ReadAsync(1);
            AssertFailure(result);
            Assert.That(result.Item2.Messages["Error"][0], Does.Contain("400"));
            AssertRequest();
        }

        private static async Task<Tuple<AddressBookContact[], ResultResponse, string>> ReadAsync(int scenario)
        {
            switch (scenario)
            {
                case 0:
                    var value = new AddressBookContactsManagerV5(Token).GetDepotsFromAddressBook(out var error);
                    return Tuple.Create(value, error, (string)null);
                case 1:
                    return await new AddressBookContactsManagerV5(Token).GetDepotsFromAddressBookAsync();
                case 2:
                    var facadeValue = new Route4MeManagerV5(Token).GetDepotsFromAddressBook(out var facadeError);
                    return Tuple.Create(facadeValue, facadeError, (string)null);
                case 3:
                    return await new Route4MeManagerV5(Token).GetDepotsFromAddressBookAsync();
                default:
                    throw new ArgumentOutOfRangeException(nameof(scenario));
            }
        }

        private static void AssertFailure(Tuple<AddressBookContact[], ResultResponse, string> result)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            Assert.That(result.Item3, Is.Null);
        }

        private void AssertRequest()
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/address-book/addresses/depots"));
            Assert.That(_handler.Uri.GetComponents(UriComponents.Query, UriFormat.UriEscaped), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer " + Token));
            Assert.That(_handler.HasBody, Is.False);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "[{\"address_id\":4294967301,\"address_alias\":\"Synthetic depot\","
                + "\"cached_lat\":0,\"cached_lng\":-12.25},{\"address_id\":7,\"address_alias\":\"Second depot\"}]";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Requests { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasBody { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasBody = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StringContent(Body, Encoding.UTF8, "application/json")
                });
            }
        }
    }
}