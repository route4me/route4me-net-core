using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.RouteDestinations;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DestinationColumnContractTests
    {
        [Test]
        public Task SyncDestinationColumnEditPreservesPayloadAndResponse()
        {
            return AssertRequestContract(false);
        }

        [Test]
        public Task AsyncDestinationColumnEditPreservesPayloadAndResponse()
        {
            return AssertRequestContract(true);
        }

        private static async Task AssertRequestContract(bool useAsync)
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            var cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var origin = new Uri(R4MEInfrastructureSettingsV5.RouteDestinationsColumns).GetLeftPart(UriPartial.Authority);
            var previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            object previousClient;
            using (var handler = new CaptureHandler())
            {
                lock (cacheLock)
                {
                    previousClient = cache[origin];
                    cache.Remove(origin);
                    Route4MeConfig.HttpMessageHandlerFactory = () => handler;
                }

                try
                {
                    var manager = new RouteDestinationsManagerV5("unused");
                    var request = new EditDestinationColumnsRequest
                    {
                        ColumnsConfiguratorKey = "fixture-columns",
                        Order = new[] { "route_id", "destination_alias" }
                    };
                    EditDestinationColumnsResponse response;
                    if (useAsync)
                    {
                        var result = await manager.EditDestinationColumnsAsync(request);
                        Assert.That(result.Item2, Is.Null);
                        response = result.Item1;
                    }
                    else
                    {
                        response = manager.EditDestinationColumns(request, out ResultResponse error);
                        Assert.That(error, Is.Null);
                    }

                    Assert.That(handler.RequestCount, Is.EqualTo(1));
                    Assert.That(handler.Method, Is.EqualTo(HttpMethod.Put));
                    Assert.That(handler.Uri.Scheme, Is.EqualTo("https"));
                    Assert.That(handler.Uri.Host, Is.EqualTo("wh.route4me.com"));
                    Assert.That(handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-destinations/columns"));
                    Assert.That(HttpUtility.ParseQueryString(handler.Uri.Query)["api_key"], Is.Null);
                    Assert.That(handler.Authorization, Is.EqualTo("Bearer unused"));
                    Assert.That(handler.MediaType, Is.EqualTo("application/json"));
                    var body = JObject.Parse(handler.Body);
                    Assert.That(body.Count, Is.EqualTo(2));
                    Assert.That((string)body["columns_configurator_key"], Is.EqualTo(request.ColumnsConfiguratorKey));
                    Assert.That(body["order"].ToObject<string[]>(), Is.EqualTo(request.Order));
                    Assert.That(response, Is.Not.Null);
                    Assert.That(response.Order, Is.EqualTo(request.Order));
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

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public string Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"order\":[\"route_id\",\"destination_alias\"]}")))
                };
            }
        }
    }
}