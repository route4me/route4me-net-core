using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.AddressBookContact;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ContactAreaRemovalResultTests
    {
        [TestCase(false, "Success")]
        [TestCase(true, "Success")]
        [TestCase(false, "HttpError")]
        [TestCase(true, "HttpError")]
        [TestCase(false, "TransportError")]
        [TestCase(true, "TransportError")]
        public async Task RemovalResultMatchesErrorResponse(bool useAsync, string responseKind)
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            var cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var origin = new Uri(R4MEInfrastructureSettingsV5.ContactsDeleteByAreas).GetLeftPart(UriPartial.Authority);
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            object previousClient;
            using (var handler = new RemovalHandler(responseKind))
            {
                lock (cacheLock)
                {
                    previousClient = cache[origin];
                    cache.Remove(origin);
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                }

                try
                {
                    var manager = new AddressBookContactsManagerV5("unused");
                    var filter = new AddressBookContactsFilter { Query = "fixture contacts" };
                    bool succeeded;
                    ResultResponse error;
                    if (useAsync)
                    {
                        var response = await manager.RemoveAddressBookContactsByAreasAsync(filter);
                        succeeded = response.Item1;
                        error = response.Item2;
                    }
                    else
                    {
                        succeeded = manager.RemoveAddressBookContactsByAreas(filter, out error);
                    }

                    Assert.That(handler.RequestCount, Is.EqualTo(1));
                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Delete));
                    Assert.That(handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettingsV5.ContactsDeleteByAreas));
                    Assert.That((string)JObject.Parse(handler.Body)["query"], Is.EqualTo(filter.Query));
                    Assert.That(succeeded, Is.EqualTo(responseKind == "Success"));
                    if (responseKind == "Success")
                    {
                        Assert.That(error, Is.Null);
                    }
                    else
                    {
                        Assert.That(error, Is.Not.Null);
                        Assert.That(error.Status, Is.False);
                        var expectedError = responseKind == "HttpError" ? "fixture HTTP error" : "fixture transport error";
                        Assert.That(error.Messages.Values.SelectMany(messages => messages), Does.Contain(expectedError));
                    }
                }
                finally
                {
                    lock (cacheLock)
                    {
                        var testClient = cache[origin];
                        cache.Remove(origin);
                        if (previousClient != null) cache.Add(origin, previousClient);
                        Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                        if (testClient != null)
                            ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                    }
                }
            }
        }

        private sealed class RemovalHandler : HttpMessageHandler
        {
            private readonly string _responseKind;

            public RemovalHandler(string responseKind)
            {
                _responseKind = responseKind;
            }

            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (_responseKind == "TransportError") throw new HttpRequestException("fixture transport error");
                return new HttpResponseMessage(_responseKind == "Success" ? HttpStatusCode.OK : HttpStatusCode.BadRequest)
                {
                    Content = _responseKind == "Success"
                        ? (HttpContent)new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"status\":true}")))
                        : new StringContent("fixture HTTP error")
                };
            }
        }
    }
}