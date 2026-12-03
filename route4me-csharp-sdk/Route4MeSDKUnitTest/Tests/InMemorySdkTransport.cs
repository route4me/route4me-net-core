using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    // Use in non-parallel fixtures. Isolate the fixed endpoint's cache entry for the test.
    internal sealed class InMemorySdkTransport : IDisposable
    {
        private readonly string _origin;
        private readonly IDictionary _clients;
        private readonly object _syncRoot;
        private readonly object _previousClient;
        private readonly Func<HttpMessageHandler> _previousFactory;
        private readonly Handler _handler;

        public InMemorySdkTransport(string endpoint, string responseBody, HttpStatusCode status = HttpStatusCode.OK)
        {
            _origin = new Uri(endpoint).GetLeftPart(UriPartial.Authority);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager", true);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", flags).GetValue(null);
            _syncRoot = holder.GetField("SyncRoot", flags).GetValue(null);
            _handler = new Handler(responseBody, status);
            lock (_syncRoot)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        public HttpMethod Method => _handler.Method;
        public Uri RequestUri => _handler.RequestUri;
        public int RequestCount => _handler.RequestCount;

        public void Dispose()
        {
            lock (_syncRoot)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        private sealed class Handler : HttpMessageHandler
        {
            private readonly string _responseBody;
            private readonly HttpStatusCode _status;

            public Handler(string responseBody, HttpStatusCode status)
            {
                _responseBody = responseBody;
                _status = status;
            }

            public HttpMethod Method { get; private set; }
            public Uri RequestUri { get; private set; }
            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                RequestUri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(_status)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(_responseBody))),
                    RequestMessage = request
                });
            }
        }
    }
}