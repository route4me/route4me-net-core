using System;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyDistanceTests
    {
        private const string ApiKey = "key+&";
        private readonly RecordingHandler handler = new RecordingHandler();
        private TransportScope transport;

        [OneTimeSetUp]
        public void InstallHandler()
        {
            transport = new TransportScope(handler);
        }

        [OneTimeTearDown]
        public void RestoreHandler()
        {
            transport?.Dispose();
        }

        [SetUp]
        public void ResetResponse()
        {
            handler.Calls = 0;
            handler.Status = HttpStatusCode.OK;
            handler.Body = string.Empty;
            handler.Failure = null;
        }

        [TestCase(false, "0.00000000000000000001")]
        [TestCase(true, "Missing or invalid start and end address.")]
        [TestCase(true, "")]
        public async Task PreservesServiceTextAndEscapesEachInput(bool asyncCall, string body)
        {
            var manager = new Route4MeManager(ApiKey);
            const string start = "1 Québec St #4 & Main";
            const string end = "A+B / 5%";
            handler.Body = body;
            string text, error;
            if (asyncCall)
            {
                var result = await manager.CalculateDistanceAsync(start, end);
                text = result.Item1;
                error = result.Item2;
            }
            else
            {
                text = manager.CalculateDistance(start, end, out error);
            }
            Assert.That(error, Is.Empty);
            Assert.That(text, Is.EqualTo(body));
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(handler.Url, Is.EqualTo("https://api.route4me.com/api/distance.php?api_key=key%2B%26" +
                "&start=1%20Qu%C3%A9bec%20St%20%234%20%26%20Main&end=A%2BB%20%2F%205%25"));
        }

        [TestCase(null, "end", ApiKey)]
        [TestCase("start", "  ", ApiKey)]
        [TestCase("start", "end", "")]
        public void RejectsMissingInputsBeforeSending(string start, string end, string key)
        {
            Assert.That(new Route4MeManager(key).CalculateDistance(start, end, out var error), Is.Null);
            Assert.That(error, Is.Not.Empty);
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void ReportsHttpFailureWithoutExposingTheBody()
        {
            handler.Status = HttpStatusCode.BadRequest;
            handler.Body = ApiKey;
            Assert.That(new Route4MeManager(ApiKey).CalculateDistance("a", "b", out var error), Is.Null);
            Assert.That(error, Is.EqualTo("Distance request failed (HTTP 400)."));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReportsTransportErrorsWithoutExposingRequestDetails(bool canceled)
        {
            if (canceled)
                handler.Failure = new TaskCanceledException(ApiKey);
            else
                handler.Failure = new HttpRequestException(ApiKey);
            var result = await new Route4MeManager(ApiKey).CalculateDistanceAsync("a", "b");
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            Assert.That(result.Item2, Does.Not.Contain(ApiKey));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestoresThePreviousCachedClientAfterScopeExit(bool failInsideScope)
        {
            var previousClient = transport.CachedWrapper;
            var previousAccess = previousClient.GetType().GetProperty("LastAccess").GetValue(previousClient);
            var previousReferences = previousClient.GetType().GetProperty("RefCount").GetValue(previousClient);
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            var nestedHandler = new RecordingHandler
            {
                Body = "nested",
                Status = HttpStatusCode.OK
            };
            Action exercise = () =>
            {
                using (var nestedTransport = new TransportScope(nestedHandler))
                {
                    Assert.That(nestedTransport.CachedWrapper, Is.Not.SameAs(previousClient));
                    Assert.That(new Route4MeManager(ApiKey).CalculateDistance("a", "b", out var error), Is.EqualTo("nested"));
                    Assert.That(error, Is.Empty);
                    if (failInsideScope) throw new InvalidOperationException("Synthetic scope failure.");
                }
            };
            if (failInsideScope) Assert.Throws<InvalidOperationException>(() => exercise());
            else exercise();

            Assert.That(nestedHandler.Calls, Is.EqualTo(1));
            Assert.That(nestedHandler.DisposeCalls, Is.EqualTo(1));
            Assert.That(handler.Calls, Is.Zero);
            Assert.That(handler.DisposeCalls, Is.Zero);
            Assert.That(transport.CachedWrapper, Is.SameAs(previousClient));
            Assert.That(previousClient.GetType().GetProperty("LastAccess").GetValue(previousClient), Is.EqualTo(previousAccess));
            Assert.That(previousClient.GetType().GetProperty("RefCount").GetValue(previousClient), Is.EqualTo(previousReferences));
            Assert.That(Route4MeConfig.HttpMessageHandlerFactory, Is.SameAs(previousFactory));
            handler.Body = "restored";
            Assert.That(new Route4MeManager(ApiKey).CalculateDistance("a", "b", out var restoredError), Is.EqualTo("restored"));
            Assert.That(restoredError, Is.Empty);
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        private sealed class TransportScope : IDisposable
        {
            private const string Endpoint = R4MEInfrastructureSettings.MainHost + "/api/distance.php";
            private readonly IDictionary clients;
            private readonly object cacheLock;
            private readonly object previousWrapper;
            private readonly Func<HttpMessageHandler> previousFactory;
            private readonly object ownedWrapper;
            private readonly HttpClient ownedClient;
            private bool disposed;

            public TransportScope(RecordingHandler recordingHandler)
            {
                var managerType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
                clients = (IDictionary)managerType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                cacheLock = managerType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                lock (cacheLock)
                {
                    previousWrapper = clients[Endpoint];
                    if (previousWrapper != null && (int)previousWrapper.GetType().GetProperty("RefCount").GetValue(previousWrapper) != 0)
                        throw new InvalidOperationException("Cannot replace an actively used distance client.");

                    previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                    clients.Remove(Endpoint);
                    Route4MeConfig.HttpMessageHandlerFactory = () => recordingHandler;
                    try
                    {
                        // Seed the endpoint through the SDK, without sending a request, so ownership is explicit.
                        using (var holder = (IDisposable)managerType.GetMethod("AcquireHttpClientHolder").Invoke(null,
                            new object[] { Endpoint, null, null }))
                        {
                            ownedWrapper = clients[Endpoint];
                            ownedClient = (HttpClient)ownedWrapper.GetType().GetProperty("HttpClient").GetValue(ownedWrapper);
                        }
                    }
                    catch
                    {
                        clients.Remove(Endpoint);
                        if (previousWrapper != null) clients.Add(Endpoint, previousWrapper);
                        Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                        if (ownedClient != null) ownedClient.Dispose();
                        else recordingHandler.Dispose();
                        throw;
                    }
                }
            }

            public object CachedWrapper
            {
                get
                {
                    lock (cacheLock) return clients[Endpoint];
                }
            }

            public void Dispose()
            {
                lock (cacheLock)
                {
                    if (disposed) return;
                    if (!ReferenceEquals(clients[Endpoint], ownedWrapper))
                        throw new InvalidOperationException("The fixture's distance cache entry was replaced unexpectedly.");

                    clients.Remove(Endpoint);
                    if (previousWrapper != null) clients.Add(Endpoint, previousWrapper);
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                    disposed = true;
                }
                ownedClient.Dispose();
            }
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public int Calls;
            public string Body;
            public HttpStatusCode Status;
            public Exception Failure;
            public string Url;
            public int DisposeCalls;

            protected override void Dispose(bool disposing)
            {
                if (disposing) DisposeCalls++;
                base.Dispose(disposing);
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Calls++;
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.Content, Is.Null);
                Assert.That(request.Headers.Authorization, Is.Null);
                Url = request.RequestUri.AbsoluteUri;
                if (Failure != null) throw Failure;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}