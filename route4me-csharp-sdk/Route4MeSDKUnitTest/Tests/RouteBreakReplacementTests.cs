using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteBreakReplacementTests
    {
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.RouteBreaks).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private BreakHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new BreakHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[_origin];
                _clients.Remove(_origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _clients[_origin];
                _clients.Remove(_origin);
                if (_previousClient != null) _clients.Add(_origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [Test]
        public async Task BreakRequestKeepsCallerChoice(
            [Values(false, true)] bool asynchronous,
            [Values(false, true)] bool facade,
            [Values("unset", "keep", "replace", "replace-then-keep")] string choice)
        {
            var types = new[] { "certain_number_of_total_elapsed_time", "certain_number_of_locations", "certain_number_of_service_time", "certain_number_of_travel_time" };
            var rules = Array.ConvertAll(types, type => new RouteBreak { Type = type, Duration = 0, Params = new[] { 2, 4 } });
            var breaks = new RouteBreaks { RouteId = new[] { "r1", "r2" }, Breaks = rules };
            breaks.ParametersCollection.Add("context", "sample");
            if (choice == "replace" || choice == "replace-then-keep") breaks.ReplaceExistingBreaks = true;
            if (choice == "keep" || choice == "replace-then-keep") breaks.ReplaceExistingBreaks = false;
            var manager = new RouteManagerV5("fixture");
            var sdk = new Route4MeManagerV5("fixture");
            if (asynchronous)
            {
                var result = facade ? await sdk.InsertRouteBreaksAsync(breaks) : await manager.InsertRouteBreaksAsync(breaks);
                Assert.That(result.Item2, Is.Null);
                Assert.That(result.Item1.Status, Is.True);
            }
            else
            {
                var result = facade ? sdk.InsertRouteBreaks(breaks, out var error) : manager.InsertRouteBreaks(breaks, out error);
                Assert.That(error, Is.Null);
                Assert.That(result.Status, Is.True);
            }
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-breaks"));
            Assert.That(_handler.Uri.Query, Does.Contain("context=sample"));
            Assert.That(_handler.Body["route_id"].ToObject<string[]>(), Is.EqualTo(breaks.RouteId));
            var sent = (JArray)_handler.Body["breaks"];
            Assert.That(sent.Count, Is.EqualTo(types.Length));
            for (var index = 0; index < types.Length; index++)
            {
                Assert.That(sent[index]["type"].Value<string>(), Is.EqualTo(types[index]));
                Assert.That(sent[index]["duration"].Value<int>(), Is.Zero);
                Assert.That(sent[index]["params"].ToObject<int[]>(), Is.EqualTo(new[] { 2, 4 }));
            }
            var replace = _handler.Body.Property("replace_existing_breaks");
            if (choice == "unset")
                Assert.That(replace, Is.Null);
            else
            {
                Assert.That(replace, Is.Not.Null);
                Assert.That(replace.Value.Type, Is.EqualTo(JTokenType.Boolean));
                Assert.That(replace.Value.Value<bool>(), Is.EqualTo(choice == "replace"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task KeepingBreaksPreservesNullAndEmptyNestedValues(bool asynchronous)
        {
            var manager = new RouteManagerV5("fixture");
            var breaks = new RouteBreaks
            {
                ReplaceExistingBreaks = false,
                RouteId = new string[0],
                Breaks = new[] { new RouteBreak(), new RouteBreak { Type = "", Params = new int[0] }, null }
            };
            if (asynchronous)
            {
                var result = await manager.InsertRouteBreaksAsync(breaks);
                Assert.That(result.Item2, Is.Null);
            }
            else
            {
                manager.InsertRouteBreaks(breaks, out var error);
                Assert.That(error, Is.Null);
            }
            var expected = JObject.Parse("{\"route_id\":[],\"breaks\":[{},{\"type\":\"\",\"params\":[]},null],\"replace_existing_breaks\":false}");
            Assert.That(JToken.DeepEquals(_handler.Body, expected), Is.True);
        }

        [TestCase(null)]
        [TestCase(false)]
        [TestCase(true)]
        public void StandaloneDataContractKeepsExistingBehavior(bool? choice)
        {
            var breaks = new RouteBreaks();
            if (choice.HasValue) breaks.ReplaceExistingBreaks = choice.Value;
            var json = JObject.Parse(R4MeUtils.SerializeObjectToJson(breaks));
            Assert.That(breaks.ReplaceExistingBreaks, Is.EqualTo(choice ?? false));
            Assert.That(json.Property("replace_existing_breaks") != null, Is.EqualTo(choice == true));
        }

        private sealed class BreakHandler : HttpMessageHandler
        {
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public JObject Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Method = request.Method;
                Uri = request.RequestUri;
                Body = JObject.Parse(await request.Content.ReadAsStringAsync().ConfigureAwait(false));
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"status\":true}")))
                };
            }
        }
    }
}