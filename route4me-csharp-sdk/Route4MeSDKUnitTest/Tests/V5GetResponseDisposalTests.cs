using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V5GetResponseDisposalTests
    {
        // The returned response owns content disposal; no separate stream disposal is added.
        private const int ExpectedOwnedDisposals = 1;
        private Func<HttpMessageHandler> _previousFactory;
        private int _previousRetries;
        private TimeSpan _previousDelay;
        private bool _previousCircuitBreaker;
        private IDictionary _cache;
        private object _cacheLock;
        private string _origin;
        private string _url;
        private CaptureHandler _handler;
        private ProbeManager _manager;

        [SetUp]
        public void InstallTransport()
        {
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _previousRetries = Route4MeConfig.RetryCount;
            _previousDelay = Route4MeConfig.RetryInitialDelay;
            _previousCircuitBreaker = Route4MeConfig.EnableCircuitBreaker;
            Route4MeConfig.RetryCount = 0;
            Route4MeConfig.EnableCircuitBreaker = false;
            _origin = "https://wh-get-disposal-" + Guid.NewGuid().ToString("N") + ".invalid";
            _url = _origin + "/modules/api/v5.0/fixture";
            _handler = new CaptureHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            _manager = new ProbeManager();
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var client = _cache[_origin];
                _cache.Remove(_origin);
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
            foreach (var response in _handler.Responses)
                if (response.DisposeCalls == 0) response.Dispose();
            _handler.Dispose();
            Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            Route4MeConfig.RetryCount = _previousRetries;
            Route4MeConfig.RetryInitialDelay = _previousDelay;
            Route4MeConfig.EnableCircuitBreaker = _previousCircuitBreaker;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task TypedSuccessKeepsItsResultAndOwnerLifetime(int scenario)
        {
            var response = await _manager.GetAsync<TestResult>(_url, scenario % 2 != 0, scenario >= 2, false);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Value, Is.EqualTo("fixture-value"));
            Assert.That(response.Item3, Is.Null);
            AssertOwnedLifetime();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task StringSuccessKeepsItsResultAndOwnerLifetime(int scenario)
        {
            _handler.Body = "raw text\r\n東京";
            var response = await _manager.GetAsync<string>(_url, scenario != 0, false, true);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1, Is.EqualTo(_handler.Body));
            Assert.That(response.Item3, Is.Null);
            AssertOwnedLifetime();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task HttpFailureKeepsItsErrorAndOwnerLifetime(int scenario)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            if (scenario >= 4)
            {
                var response = await _manager.GetAsync<string>(_url, scenario % 2 != 0, false, true);
                AssertFailure(response.Item1, response.Item2);
                Assert.That(response.Item3, Is.Null);
            }
            else
            {
                var response = await _manager.GetAsync<TestResult>(_url, scenario % 2 != 0, scenario >= 2, false);
                AssertFailure(response.Item1, response.Item2);
                Assert.That(response.Item3, Is.Null);
            }
            AssertOwnedLifetime();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ParseFailureKeepsItsErrorAndOwnerLifetime(int scenario)
        {
            _handler.Body = "{";
            var response = await _manager.GetAsync<TestResult>(_url, scenario % 2 != 0, scenario >= 2, false);
            AssertFailure(response.Item1, response.Item2);
            Assert.That(response.Item3, Is.Null);
            AssertOwnedLifetime();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task NullTypedResultKeepsItsOwnerLifetime(int scenario)
        {
            _handler.Body = "null";
            var response = await _manager.GetAsync<TestResult>(_url, scenario % 2 != 0, scenario >= 2, false);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item3, Is.Null);
            AssertOwnedLifetime();
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task CancellationKeepsItsExistingErrorMapping(int scenario)
        {
            _handler.Cancel = true;
            var response = await _manager.GetAsync<TestResult>(_url, scenario != 0, false, false);
            AssertFailure(response.Item1, response.Item2);
            Assert.That(response.Item2.Messages["Error"][0], Does.Contain(scenario == 0 ? "A task was canceled." : "Synthetic cancellation."));
            Assert.That(response.Item2.Messages.ContainsKey("InnerException Error"), Is.EqualTo(scenario == 0));
            Assert.That(response.Item3, Is.Null);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Responses, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task RetriesKeepTheirRequestCountAndFinalOwnerLifetime(int scenario)
        {
            Route4MeConfig.RetryCount = 1;
            Route4MeConfig.RetryInitialDelay = TimeSpan.Zero;
            _handler.RetryFirst = true;
            var response = await _manager.GetAsync<TestResult>(_url, scenario != 0, false, false);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Value, Is.EqualTo("fixture-value"));
            Assert.That(_handler.Requests, Is.EqualTo(2));
            Assert.That(_handler.Responses, Has.Count.EqualTo(2));
            AssertOwner(_handler.Responses[1]);
        }

        [Test]
        public void PublicReadStringStillClosesItsInput()
        {
            var stream = new ObservedStream(Encoding.UTF8.GetBytes("unchanged"));
            Assert.That(stream.ReadString(), Is.EqualTo("unchanged"));
            Assert.That(stream.DisposeCalls, Is.EqualTo(1));
        }

        private void AssertOwnedLifetime()
        {
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(_url));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("unused"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Responses, Has.Count.EqualTo(1));
            AssertOwner(_handler.Responses[0]);
        }

        private static void AssertOwner(ObservedResponse response)
        {
            TestContext.Progress.WriteLine($"Observed response/content Dispose calls: {response.DisposeCalls}/{response.ObservedContent.DisposeCalls}");
            Assert.That(response.DisposeCalls, Is.EqualTo(ExpectedOwnedDisposals));
            Assert.That(response.ObservedContent.DisposeCalls, Is.EqualTo(ExpectedOwnedDisposals));
        }

        private static void AssertFailure(object value, ResultResponse error)
        {
            Assert.That(value, Is.Null);
            Assert.That(error, Is.Not.Null);
            Assert.That(error.Status, Is.False);
            Assert.That(error.Messages.ContainsKey("Error"), Is.True);
        }

        [DataContract]
        public sealed class TestResult
        {
            [DataMember(Name = "value")]
            public string Value { get; set; }
        }

        private sealed class ProbeManager : Route4MeManagerBase
        {
            public ProbeManager() : base("unused") { }

            public async Task<Tuple<T, ResultResponse, string>> GetAsync<T>(string url, bool asynchronous, bool newtonsoft, bool text) where T : class
            {
                if (asynchronous)
                    return await GetJsonObjectFromAPIAsync<T>(new GenericParameters(), url, HttpMethodType.Get, null, newtonsoft, text).ConfigureAwait(false);
                var result = GetJsonObjectFromAPI<T>(new GenericParameters(), url, HttpMethodType.Get, text, newtonsoft, out var error);
                return Tuple.Create(result, error, (string)null);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"value\":\"fixture-value\"}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool Cancel { get; set; }
            public bool RetryFirst { get; set; }
            public int Requests { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Uri = request.RequestUri;
                Method = request.Method;
                if (Cancel) return Task.FromException<HttpResponseMessage>(new TaskCanceledException("Synthetic cancellation."));
                var response = new ObservedResponse(RetryFirst && Requests == 1 ? HttpStatusCode.ServiceUnavailable : Status, Body);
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
            public ObservedContent(byte[] content) : base(content) { }
            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }

        private sealed class ObservedStream : MemoryStream
        {
            public ObservedStream(byte[] bytes) : base(bytes) { }
            public int DisposeCalls { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }
        }
    }
}