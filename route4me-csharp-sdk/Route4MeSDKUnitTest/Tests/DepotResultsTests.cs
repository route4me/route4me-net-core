using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DepotResultsTests
    {
        private const string Origin = "https://wh.route4me.com";
        private const string Token = "synthetic-depot-token";
        private const string DepotBody = "[{\"address_id\":4294967301,\"address_1\":\"Synthetic depot\","
            + "\"member_id\":4294967302,\"address_alias\":\"Depot \\\"A\\\" 東京\",\"address_stop_type\":\"DEPOT\","
            + "\"cached_lat\":0,\"cached_lng\":-12.25,\"curbside_lat\":0,\"curbside_lng\":0,"
            + "\"address_custom_data\":{\"fixture\":\"retained\"},\"unknown_field\":\"ignored\"},"
            + "{\"address_id\":7,\"address_1\":\"Second synthetic depot\"}]";

        private Func<HttpMessageHandler> _previousFactory;
        private int _previousRetries;
        private bool _previousCircuitBreaker;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private AddressBookContactsManagerV5 _manager;
        private Route4MeManagerV5 _facade;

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
            _manager = new AddressBookContactsManagerV5(Token);
            _facade = new Route4MeManagerV5(Token);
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
                foreach (var response in _handler.Responses)
                    if (response.DisposeCalls == 0) response.Dispose();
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
            Assert.That(result.Item1, Is.Not.Null, "The typed depot array must survive the response reader.");
            Assert.That(result.Item1.Length, Is.EqualTo(2));
            Assert.That(result.Item1[0].AddressId, Is.EqualTo(4294967301L));
            Assert.That(result.Item1[0].MemberId, Is.EqualTo(4294967302L));
            Assert.That(result.Item1[0].Address1, Is.EqualTo("Synthetic depot"));
            Assert.That(result.Item1[0].AddressAlias, Is.EqualTo("Depot \"A\" 東京"));
            Assert.That(result.Item1[0].AddressStopType, Is.EqualTo("DEPOT"));
            Assert.That(result.Item1[0].CachedLat, Is.Zero);
            Assert.That(result.Item1[0].CachedLng, Is.EqualTo(-12.25));
            Assert.That(result.Item1[0].CurbsideLat, Is.EqualTo(0));
            Assert.That(result.Item1[0].CurbsideLng, Is.EqualTo(0));
            var customData = (Dictionary<string, string>)result.Item1[0].AddressCustomData;
            Assert.That(customData["fixture"], Is.EqualTo("retained"));
            Assert.That(result.Item1[1].AddressId, Is.EqualTo(7));
            Assert.That(result.Item1[1].Address1, Is.EqualTo("Second synthetic depot"));
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyArrayRemainsAnEmptyArray(int scenario)
        {
            _handler.Body = "[]";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Not.Null, "An empty depot array must not become a missing result.");
            Assert.That(result.Item1, Is.Empty);
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task NullJsonKeepsMissingResultSemantics(int scenario)
        {
            _handler.Body = "null";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Null);
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task EmptyBodyKeepsMissingResultSemantics(int scenario)
        {
            _handler.Body = "";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Null);
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task NullEntriesKeepTheirArrayPositions(int scenario)
        {
            _handler.Body = "[null,{\"address_id\":8}]";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Length, Is.EqualTo(2));
            Assert.That(result.Item1[0], Is.Null);
            Assert.That(result.Item1[1].AddressId, Is.EqualTo(8));
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task MissingOptionalFieldsKeepExistingDefaults(int scenario)
        {
            _handler.Body = "[{\"address_id\":9}]";
            var result = await ReadAsync(scenario);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Length, Is.EqualTo(1));
            Assert.That(result.Item1[0].AddressId, Is.EqualTo(9));
            Assert.That(result.Item1[0].MemberId, Is.Null);
            Assert.That(result.Item1[0].AddressAlias, Is.Null);
            Assert.That(result.Item1[0].CurbsideLat, Is.Null);
            Assert.That(result.Item1[0].CachedLat, Is.Zero);
            AssertSuccessBoundary(result);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task MalformedJsonIsReported(int scenario)
        {
            _handler.Body = "[{";
            AssertFailure(await ReadAsync(scenario));
            AssertTransport(1);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task NonArrayJsonIsReported(int scenario)
        {
            _handler.Body = "{\"status\":false}";
            AssertFailure(await ReadAsync(scenario));
            AssertTransport(1);
        }

        public static IEnumerable<TestCaseData> HttpFailures()
        {
            for (var scenario = 0; scenario < 4; scenario++)
                foreach (var status in new[] { 400, 404, 500 })
                    yield return new TestCaseData(scenario, status).SetName("DepotHttpError_" + scenario + "_" + status);
        }

        [TestCaseSource(nameof(HttpFailures))]
        public async Task HttpFailureKeepsErrorMapping(int scenario, int status)
        {
            _handler.Status = (HttpStatusCode)status;
            var result = await ReadAsync(scenario);
            AssertFailure(result);
            Assert.That(result.Item2.Messages["Error"][0], Does.Contain(status.ToString(CultureInfo.InvariantCulture)));
            AssertTransport(1);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task TransportFailureKeepsErrorMapping(int scenario)
        {
            _handler.FailTransport = true;
            var result = await ReadAsync(scenario);
            AssertFailure(result);
            Assert.That(result.Item2.Messages["Error"][0], Does.Contain("Synthetic depot transport failure."));
            Assert.That(_handler.Responses, Is.Empty);
            AssertTransport(1);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task RepeatedCallsKeepIndependentResults(int scenario)
        {
            var first = await ReadAsync(scenario);
            Assert.That(first.Item2, Is.Null);
            Assert.That(first.Item1, Is.Not.Null);
            _handler.Body = "[{\"address_id\":11}]";
            var second = await ReadAsync(scenario);
            Assert.That(second.Item2, Is.Null);
            Assert.That(second.Item1, Is.Not.Null);
            Assert.That(second.Item1, Is.Not.SameAs(first.Item1));
            Assert.That(first.Item1[0].AddressId, Is.EqualTo(4294967301L));
            Assert.That(second.Item1[0].AddressId, Is.EqualTo(11));
            Assert.That(first.Item3, Is.Null);
            Assert.That(second.Item3, Is.Null);
            AssertTransport(2);
        }

        private async Task<Tuple<AddressBookContact[], ResultResponse, string>> ReadAsync(int scenario)
        {
            switch (scenario)
            {
                case 0:
                    var value = _manager.GetDepotsFromAddressBook(out var error);
                    return Tuple.Create(value, error, (string)null);
                case 1:
                    return await _manager.GetDepotsFromAddressBookAsync();
                case 2:
                    var facadeValue = _facade.GetDepotsFromAddressBook(out var facadeError);
                    return Tuple.Create(facadeValue, facadeError, (string)null);
                case 3:
                    return await _facade.GetDepotsFromAddressBookAsync();
                default:
                    throw new ArgumentOutOfRangeException(nameof(scenario));
            }
        }

        private void AssertSuccessBoundary(Tuple<AddressBookContact[], ResultResponse, string> result)
        {
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item3, Is.Null);
            AssertTransport(1);
        }

        private static void AssertFailure(Tuple<AddressBookContact[], ResultResponse, string> result)
        {
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            Assert.That(result.Item3, Is.Null);
        }

        private void AssertTransport(int count)
        {
            Assert.That(_handler.Requests, Has.Count.EqualTo(count));
            foreach (var request in _handler.Requests)
            {
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
                Assert.That(request.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/address-book/addresses/depots"));
                Assert.That(request.Uri.GetComponents(UriComponents.Query, UriFormat.UriEscaped), Is.Empty);
                Assert.That(request.Authorization, Is.EqualTo("Bearer " + Token));
                Assert.That(request.HasBody, Is.False);
            }
            foreach (var response in _handler.Responses)
            {
                Assert.That(response.DisposeCalls, Is.EqualTo(1));
                Assert.That(response.ObservedContent.DisposeCalls, Is.EqualTo(1));
            }
        }

        private sealed class RequestSnapshot
        {
            public HttpMethod Method { get; set; }
            public Uri Uri { get; set; }
            public string Authorization { get; set; }
            public bool HasBody { get; set; }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = DepotBody;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool FailTransport { get; set; }
            public List<RequestSnapshot> Requests { get; } = new List<RequestSnapshot>();
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(new RequestSnapshot
                {
                    Method = request.Method,
                    Uri = request.RequestUri,
                    Authorization = request.Headers.Authorization?.ToString(),
                    HasBody = request.Content != null
                });
                if (FailTransport)
                    return Task.FromException<HttpResponseMessage>(new HttpRequestException("Synthetic depot transport failure."));
                var response = new ObservedResponse(Status, Body);
                Responses.Add(response);
                return Task.FromResult<HttpResponseMessage>(response);
            }
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status, string body) : base(status)
            {
                ObservedContent = new ObservedContent(Encoding.UTF8.GetBytes(body));
                Content = ObservedContent;
            }

            public ObservedContent ObservedContent { get; }
            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }

        private sealed class ObservedContent : ByteArrayContent
        {
            public ObservedContent(byte[] bytes) : base(bytes)
            {
                Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }
    }
}