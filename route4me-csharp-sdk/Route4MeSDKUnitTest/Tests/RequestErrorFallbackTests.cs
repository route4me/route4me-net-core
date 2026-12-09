using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RequestErrorFallbackTests
    {
        private const string ReasonPhrase = "Upstream failure";
        private const string RequestBody = "{\"synthetic_id\":17}";

        [TestCase("JsonSync", "MissingRequest")]
        [TestCase("JsonSync", "MissingContent")]
        [TestCase("JsonSync", "WithContent")]
        [TestCase("JsonAsync", "MissingRequest")]
        [TestCase("JsonAsync", "MissingContent")]
        [TestCase("JsonAsync", "WithContent")]
        [TestCase("XmlSync", "MissingRequest")]
        [TestCase("XmlSync", "MissingContent")]
        [TestCase("XmlSync", "WithContent")]
        [TestCase("XmlAsync", "MissingRequest")]
        [TestCase("XmlAsync", "MissingContent")]
        [TestCase("XmlAsync", "WithContent")]
        public async Task MalformedErrorPreservesReasonAndOptionalRequestBody(string helper, string requestShape)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            using (var handler = new MalformedErrorHandler(requestShape))
            {
                try
                {
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    var result = await InvokeHelper(helper, $"https://{Guid.NewGuid():N}.invalid/request");

                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                    Assert.That(result.Item1, Is.Null.Or.Empty);
                    if (requestShape == "WithContent")
                    {
                        Assert.That(result.Item2, Is.EqualTo(
                            $"{ReasonPhrase}; Request content: {Environment.NewLine} {RequestBody}"));
                    }
                    else
                    {
                        Assert.That(result.Item2, Is.EqualTo(ReasonPhrase));
                    }
                }
                finally
                {
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                }
            }

            if (requestShape == "MissingContent" && (helper == "JsonSync" || helper == "JsonAsync"))
                await AssertPublicRemovalFailureThenSuccess(helper == "JsonAsync");
        }

        private static async Task AssertPublicRemovalFailureThenSuccess(bool isAsync)
        {
            var handler = new MalformedErrorHandler("MissingContent");
            using (var transport = new PublicTransportScope(handler))
            {
                var manager = new Route4MeManager(string.Empty);
                var failed = await InvokePublicRemoval(manager, isAsync);

                Assert.That(failed.Item1, Is.False);
                Assert.That(failed.Item2, Is.EqualTo(ReasonPhrase));
                Assert.That(handler.Calls, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                Assert.That(handler.RequestUri.GetLeftPart(UriPartial.Path),
                    Is.EqualTo(R4MEInfrastructureSettings.AddressBook));
                Assert.That(handler.ResponseRequestHasContent, Is.False);

                handler.ReturnSuccess = true;
                var succeeded = await InvokePublicRemoval(manager, isAsync);

                Assert.That(succeeded.Item1, Is.True);
                Assert.That(succeeded.Item2, Is.Empty);
                Assert.That(handler.Calls, Is.EqualTo(2));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                Assert.That(handler.RequestUri.GetLeftPart(UriPartial.Path),
                    Is.EqualTo(R4MEInfrastructureSettings.AddressBook));
            }
        }

        private static async Task<Tuple<bool, string>> InvokePublicRemoval(Route4MeManager manager, bool isAsync)
        {
#pragma warning disable CS0618
            if (isAsync) return await manager.RemoveAddressBookContactsAsync(new[] { "17" });
            var result = manager.RemoveAddressBookContacts(new[] { "17" }, out var error);
#pragma warning restore CS0618
            return Tuple.Create(result, error);
        }

        private sealed class PublicTransportScope : IDisposable
        {
            private const string Origin = R4MEInfrastructureSettings.MainHost;
            private readonly IDictionary _clients;
            private readonly object _cacheLock;
            private readonly object _previousWrapper;
            private readonly Func<HttpMessageHandler> _previousFactory;
            private readonly object _ownedWrapper;
            private readonly HttpClient _ownedClient;

            public PublicTransportScope(HttpMessageHandler handler)
            {
                var managerType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
                _clients = (IDictionary)managerType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                    .GetValue(null);
                _cacheLock = managerType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                lock (_cacheLock)
                {
                    _previousWrapper = _clients[Origin];
                    if (_previousWrapper != null &&
                        (int)_previousWrapper.GetType().GetProperty("RefCount").GetValue(_previousWrapper) != 0)
                        throw new InvalidOperationException("Cannot replace an actively used address book client.");

                    _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                    _clients.Remove(Origin);
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                    try
                    {
                        // Seed the SDK cache without sending a request, making fixture ownership explicit.
                        using (var holder = (IDisposable)managerType.GetMethod("AcquireHttpClientHolder").Invoke(null,
                            new object[] { Origin, null, null }))
                        {
                            _ownedWrapper = _clients[Origin];
                            _ownedClient = (HttpClient)_ownedWrapper.GetType().GetProperty("HttpClient").GetValue(_ownedWrapper);
                        }
                    }
                    catch
                    {
                        _clients.Remove(Origin);
                        if (_previousWrapper != null) _clients.Add(Origin, _previousWrapper);
                        Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                        if (_ownedClient != null) _ownedClient.Dispose();
                        else handler.Dispose();
                        throw;
                    }
                }
            }

            public void Dispose()
            {
                lock (_cacheLock)
                {
                    if (!ReferenceEquals(_clients[Origin], _ownedWrapper))
                        throw new InvalidOperationException("The fixture's address book cache entry was replaced unexpectedly.");

                    _clients.Remove(Origin);
                    if (_previousWrapper != null) _clients.Add(Origin, _previousWrapper);
                    Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                }
                _ownedClient.Dispose();
            }
        }

        private static async Task<Tuple<string, string>> InvokeHelper(string helper, string url)
        {
            var manager = new Route4MeManager("unused");
            var methods = typeof(Route4MeManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
            var parameters = new GenericParameters();

            switch (helper)
            {
                case "JsonSync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetJsonObjectFromAPI" &&
                            candidate.GetParameters().Length == 7).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, false, null };
                        var result = (string)method.Invoke(manager, arguments);
                        return Tuple.Create(result, (string)arguments[6]);
                    }
                case "JsonAsync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetJsonObjectFromAPIAsync" &&
                            candidate.GetParameters().Length == 6).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, false };
                        return await (Task<Tuple<string, string>>)method.Invoke(manager, arguments);
                    }
                case "XmlSync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPI" &&
                            candidate.GetParameters().Length == 6);
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false, null };
                        var result = (string)method.Invoke(manager, arguments);
                        return Tuple.Create(result, (string)arguments[5]);
                    }
                case "XmlAsync":
                    {
                        var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPIAsync" &&
                            candidate.GetParameters().Length == 5).MakeGenericMethod(typeof(string));
                        var arguments = new object[] { parameters, url, HttpMethodType.Delete, null, false };
                        return await (Task<Tuple<string, string>>)method.Invoke(manager, arguments);
                    }
                default:
                    throw new ArgumentException("Unknown request helper", nameof(helper));
            }
        }

        private sealed class MalformedErrorHandler : HttpMessageHandler
        {
            private readonly string _requestShape;
            private readonly List<HttpResponseMessage> _responses = new List<HttpResponseMessage>();
            private HttpRequestMessage _responseRequest;

            public MalformedErrorHandler(string requestShape)
            {
                _requestShape = requestShape;
            }

            public HttpMethod Method { get; private set; }
            public Uri RequestUri { get; private set; }
            public int Calls { get; private set; }
            public bool ResponseRequestHasContent { get; private set; }
            public bool ReturnSuccess { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                RequestUri = request.RequestUri;
                Calls++;
                if (ReturnSuccess)
                {
                    var success = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        RequestMessage = request,
                        Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"status\":true}")))
                    };
                    _responses.Add(success);
                    return Task.FromResult(success);
                }

                if (_requestShape == "MissingRequest")
                {
                    // HttpClient supplies the original request when the response omits it.
                    // Keep that request bodyless so its fallback must preserve the server reason.
                    request.Content?.Dispose();
                    request.Content = null;
                }
                else
                {
                    // A redirected response may point to a different, bodyless request.
                    _responseRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri, "/redirected"));
                    if (_requestShape == "WithContent")
                        _responseRequest.Content = new StringContent(RequestBody);
                }

                ResponseRequestHasContent = _responseRequest?.Content != null;
                var failure = new HttpResponseMessage(HttpStatusCode.BadGateway)
                {
                    ReasonPhrase = ReasonPhrase,
                    RequestMessage = _responseRequest,
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("<malformed>")))
                };
                _responses.Add(failure);
                return Task.FromResult(failure);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    foreach (var response in _responses) response.Dispose();
                    _responseRequest?.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}