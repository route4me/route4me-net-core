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

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteCustomDataArrayTests
    {
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClients.Clear();
                foreach (var origin in new[] { R4MEInfrastructureSettings.MainHost, new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority) })
                {
                    _previousClients.Add(origin, _cache[origin]);
                    _cache.Remove(origin);
                }
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var previous in _previousClients)
                {
                    var testClient = _cache[previous.Key];
                    _cache.Remove(previous.Key);
                    if (previous.Value != null) _cache.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(false, 0)]
        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(false, 3)]
        [TestCase(false, 4)]
        [TestCase(false, 5)]
        [TestCase(false, 6)]
        [TestCase(false, 7)]
        [TestCase(true, 0)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        [TestCase(true, 3)]
        [TestCase(true, 4)]
        [TestCase(true, 5)]
        [TestCase(true, 6)]
        [TestCase(true, 7)]
        public void CustomDataShapesPreserveDocumentedFirstEntry(bool filterModel, int shape)
        {
            var values = new[]
            {
                "{\"priority\":\"first\",\"region\":\"north\"}",
                "[{\"priority\":\"first\",\"region\":\"north\"}]",
                "[{\"priority\":\"first\",\"region\":\"north\"},{\"priority\":\"second\",\"other\":\"ignored\"}]",
                "[]",
                "null",
                "{}",
                "[null,{\"priority\":\"second\"}]",
                "42"
            };
            var json = "{\"custom_data\":" + values[shape] + "}";
            var data = filterModel
                ? JsonConvert.DeserializeObject<RouteFilterResponseData>(json).RouteCustomData
                : JsonConvert.DeserializeObject<DataObjectRoute>(json).RouteCustomData;
            if (shape == 3 || shape == 4 || shape == 6 || shape == 7)
                Assert.That(data, Is.Null);
            else if (shape == 5)
                Assert.That(data, Is.Empty);
            else
                AssertFirstEntry(data);

            // Writing the normalized value retains the established object-or-null representation.
            var roundTrip = filterModel
                ? JsonConvert.SerializeObject(new RouteFilterResponseData { RouteCustomData = data })
                : JsonConvert.SerializeObject(new DataObjectRoute { RouteCustomData = data });
            var written = JObject.Parse(roundTrip)["custom_data"];
            if (data != null) Assert.That(written.Type, Is.EqualTo(JTokenType.Object));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task PublicRouteReadsRetainArrayCustomData(bool useAsync, bool list)
        {
            const string routeJson = "{\"route_id\":\"fixture-route\",\"custom_data\":[{\"priority\":\"first\",\"region\":\"north\"},{\"priority\":\"second\"}]}";
            _handler.ResponseBody = list ? "{\"data\":[" + routeJson + "]}" : "{\"data\":" + routeJson + "}";
            var manager = new RouteManagerV5("unused");
            DataObjectRoute route;
            if (list)
            {
                var parameters = new RouteParametersQuery();
                if (useAsync)
                {
                    var result = await manager.GetRoutesListAsync(parameters);
                    Assert.That(result.Item2, Is.Null);
                    Assert.That(result.Item1, Has.Length.EqualTo(1));
                    route = result.Item1[0];
                }
                else
                {
                    var result = manager.GetRoutesList(parameters, out var error);
                    Assert.That(error, Is.Null);
                    Assert.That(result, Has.Length.EqualTo(1));
                    route = result[0];
                }
            }
            else if (useAsync)
            {
                var result = await manager.GetRouteAsync("fixture-route");
                Assert.That(result.Item2, Is.Null);
                route = result.Item1.Data;
            }
            else
            {
                var result = manager.GetRoute("fixture-route", out var error);
                Assert.That(error, Is.Null);
                route = result.Data;
            }

            Assert.That(route.RouteID, Is.EqualTo("fixture-route"));
            AssertFirstEntry(route.RouteCustomData);
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(list ? HttpMethod.Post : HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(list
                ? R4MEInfrastructureSettingsV5.RoutesList
                : R4MEInfrastructureSettingsV5.Routes + "/fixture-route"));
        }

        private static void AssertFirstEntry(Dictionary<string, string> data)
        {
            Assert.That(data, Has.Count.EqualTo(2));
            Assert.That(data["priority"], Is.EqualTo("first"));
            Assert.That(data["region"], Is.EqualTo("north"));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                });
            }
        }
    }
}