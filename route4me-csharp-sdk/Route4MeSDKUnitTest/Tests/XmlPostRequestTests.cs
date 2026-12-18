using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class XmlPostRequestTests
    {
        private const string XmlPayload = "<request><marker>fixture</marker></request>";
        private const string JsonPayload = "{\"marker\":\"fixture\"}";

        [Test]
        public Task SyncXmlPostUsesSuppliedContent()
        {
            return AssertSuccessfulPost(false, true, true);
        }

        [Test]
        public Task AsyncXmlPostUsesSuppliedContent()
        {
            return AssertSuccessfulPost(true, true, true);
        }

        [Test]
        public Task SyncXmlPostSerializesMissingContent()
        {
            return AssertSuccessfulPost(false, false, true);
        }

        [Test]
        public Task AsyncXmlPostSerializesMissingContent()
        {
            return AssertSuccessfulPost(true, false, true);
        }

        [Test]
        public Task SyncXmlPostPreservesDataContractParsing()
        {
            return AssertSuccessfulPost(false, true, false);
        }

        [Test]
        public Task AsyncXmlPostPreservesDataContractParsing()
        {
            return AssertSuccessfulPost(true, true, false);
        }

        [Test]
        public Task SyncXmlPostReportsHttpFailureAndDisposesResponse()
        {
            return AssertFailedPost(false, true);
        }

        [Test]
        public Task AsyncXmlPostReportsHttpFailureAndDisposesResponse()
        {
            return AssertFailedPost(true, true);
        }

        [Test]
        public Task SyncXmlPostReportsParseFailureAndDisposesResponse()
        {
            return AssertFailedPost(false, false);
        }

        [Test]
        public Task AsyncXmlPostReportsParseFailureAndDisposesResponse()
        {
            return AssertFailedPost(true, false);
        }

        [Test]
        public Task SyncGeocodingPostsAndPreservesQueryParameters()
        {
            return AssertPublicGeocodingPost(false);
        }

        [Test]
        public Task AsyncGeocodingPostsAndPreservesQueryParameters()
        {
            return AssertPublicGeocodingPost(true);
        }

        [TestCase(false, TestName = "SyncGeocodingPreservesRawJson")]
        [TestCase(true, TestName = "AsyncGeocodingPreservesRawJson")]
        public Task GeocodingPreservesRawJson(bool asynchronous)
        {
            const string json = "{ \"addresses\" : [ \"fixture\" ] }\n";
            return AssertPublicGeocoding(asynchronous, "json", json);
        }

        private static Task AssertPublicGeocodingPost(bool asynchronous)
        {
            const string xml = "<response><address>fixture</address></response>";
            return AssertPublicGeocoding(asynchronous, "xml", xml, handler =>
            {
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.RequestBody, Is.EqualTo("{}"), "Geocoding parameters remain in the query string.");
                AssertDisposedResponse(handler);
            });
        }

        private static async Task AssertPublicGeocoding(bool asynchronous, string exportFormat, string responseBody,
            Action<PostResponseHandler> assertTransport = null)
        {
            const string addresses = "10 Main St & First Ave|20 River Rd + Suite #2";
            var parameters = new GeocodingParameters { Addresses = addresses, ExportFormat = exportFormat };
            var handler = new PostResponseHandler(HttpStatusCode.OK, responseBody);
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;

            // Public geocoding uses a fixed origin. Replace its cached client only for this
            // test so all requests use the in-memory handler, then restore the original client.
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            var cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            var cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            object previousClient;
            lock (cacheLock)
            {
                previousClient = cachedClients[R4MEInfrastructureSettings.MainHost];
                cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            }

            try
            {
                var manager = new Route4MeManager("unused");
                Tuple<string, string> result;
                if (asynchronous)
                {
                    result = await manager.GeocodingAsync(parameters);
                }
                else
                {
                    var response = manager.Geocoding(parameters, out var error);
                    result = Tuple.Create(response, error);
                }

                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.Geocoder));
                var query = HttpUtility.ParseQueryString(handler.RequestUri.Query);
                Assert.That(query["addresses"], Is.EqualTo(addresses));
                Assert.That(query["format"], Is.EqualTo(exportFormat));
                Assert.That(parameters.Addresses, Is.EqualTo(addresses));
                Assert.That(parameters.ExportFormat, Is.EqualTo(exportFormat));
                Assert.That(result.Item1, Is.EqualTo(responseBody));
                Assert.That(result.Item2, Is.Empty);
                assertTransport?.Invoke(handler);
            }
            finally
            {
                lock (cacheLock)
                {
                    var testClient = cachedClients[R4MEInfrastructureSettings.MainHost];
                    cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                    if (previousClient != null)
                        cachedClients.Add(R4MEInfrastructureSettings.MainHost, previousClient);
                    Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }

                handler.Dispose();
            }
        }

        private static async Task AssertSuccessfulPost(bool asynchronous, bool supplyContent, bool isString)
        {
            var responseBody = isString ? "<response>completed</response>" : "\"completed\"";
            var handler = new PostResponseHandler(HttpStatusCode.OK, responseBody);
            using (var content = supplyContent ? new TrackingRequestContent(XmlPayload) : null)
            {
                var result = await InvokePost(asynchronous, content, isString, handler);

                Assert.That(result.Item1, Is.EqualTo(isString ? responseBody : "completed"));
                Assert.That(result.Item2, Is.Empty);
                Assert.That(handler.RequestBody, Is.EqualTo(supplyContent ? XmlPayload : JsonPayload));
                Assert.That(handler.ContentType, Is.EqualTo(supplyContent ? "application/xml" : "text/plain"));
                AssertDisposedResponse(handler);
                if (supplyContent)
                {
                    Assert.That(handler.RequestContent, Is.SameAs(content));
                    Assert.That(content.IsDisposed, Is.False, "The caller retains ownership of supplied content.");
                }
                else
                {
                    Assert.ThrowsAsync<ObjectDisposedException>(async () => await handler.RequestContent.ReadAsStringAsync());
                }
            }
        }

        private static async Task AssertFailedPost(bool asynchronous, bool httpFailure)
        {
            var handler = new PostResponseHandler(httpFailure ? HttpStatusCode.BadGateway : HttpStatusCode.OK,
                "<not-json>");
            var result = await InvokePost(asynchronous, null, false, handler);

            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            if (httpFailure) Assert.That(result.Item2, Does.Contain("502"));
            Assert.That(handler.RequestBody, Is.EqualTo(JsonPayload));
            AssertDisposedResponse(handler);
            Assert.ThrowsAsync<ObjectDisposedException>(async () => await handler.RequestContent.ReadAsStringAsync());
        }

        private static void AssertDisposedResponse(PostResponseHandler handler)
        {
            Assert.That(handler.ResponseContent.IsDisposed, Is.True);
            Assert.That(handler.ResponseStream.IsDisposed, Is.True);
        }

        private static async Task<Tuple<string, string>> InvokePost(bool asynchronous, HttpContent content,
            bool isString, PostResponseHandler handler)
        {
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            try
            {
                Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                var manager = new Route4MeManager("unused");
                var parameters = new PostParameters { Marker = "fixture" };
                var url = $"https://{Guid.NewGuid():N}.invalid/xml-post";
                var methods = typeof(Route4MeManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic);
                Tuple<string, string> result;
                if (asynchronous)
                {
                    var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPIAsync" &&
                        candidate.IsGenericMethodDefinition && candidate.GetParameters().Length == 5)
                        .MakeGenericMethod(typeof(string));
                    result = await (Task<Tuple<string, string>>)method.Invoke(manager,
                        new object[] { parameters, url, HttpMethodType.Post, content, isString });
                }
                else
                {
                    var method = methods.Single(candidate => candidate.Name == "GetXmlObjectFromAPI" &&
                        candidate.GetParameters().Length == 6);
                    var arguments = new object[] { parameters, url, HttpMethodType.Post, content, isString, null };
                    var response = (string)method.Invoke(manager, arguments);
                    result = Tuple.Create(response, (string)arguments[5]);
                }

                Assert.That(handler.RequestCount, Is.EqualTo(1));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
                Assert.That(handler.RequestUri.AbsolutePath, Is.EqualTo("/xml-post"));
                return result;
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            }
        }

        [DataContract]
        public sealed class PostParameters : GenericParameters
        {
            [DataMember(Name = "marker")]
            public string Marker { get; set; }
        }

        private sealed class TrackingRequestContent : StringContent
        {
            public TrackingRequestContent(string content) : base(content, Encoding.UTF8, "application/xml")
            {
            }

            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class TrackingStream : MemoryStream
        {
            public TrackingStream(string content) : base(Encoding.UTF8.GetBytes(content))
            {
            }

            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class TrackingResponseContent : StreamContent
        {
            public TrackingResponseContent(Stream stream) : base(stream)
            {
            }

            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing) IsDisposed = true;
                base.Dispose(disposing);
            }
        }

        private sealed class PostResponseHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _statusCode;

            public PostResponseHandler(HttpStatusCode statusCode, string responseBody)
            {
                _statusCode = statusCode;
                ResponseStream = new TrackingStream(responseBody);
                ResponseContent = new TrackingResponseContent(ResponseStream);
            }

            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri RequestUri { get; private set; }
            public HttpContent RequestContent { get; private set; }
            public string RequestBody { get; private set; }
            public string ContentType { get; private set; }
            public TrackingStream ResponseStream { get; }
            public TrackingResponseContent ResponseContent { get; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                RequestUri = request.RequestUri;
                RequestContent = request.Content;
                if (request.Content != null)
                {
                    RequestBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                    ContentType = request.Content.Headers.ContentType?.MediaType;
                }

                return new HttpResponseMessage(_statusCode)
                {
                    ReasonPhrase = _statusCode == HttpStatusCode.OK ? "OK" : "Upstream failure",
                    Content = ResponseContent,
                    RequestMessage = request
                };
            }
        }
    }
}