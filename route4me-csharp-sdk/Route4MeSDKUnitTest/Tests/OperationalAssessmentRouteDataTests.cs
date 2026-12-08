using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OperationalAssessmentRouteDataTests
    {
        private const string IsoText = "2026-12-08T12:34:56.1234567+03:00";
        private const string Extra = ",\"extra\":{\"label\":\"" + IsoText
            + "\",\"values\":[0,false,null,{\"nested\":\"opaque\"}],\"large\":3000000000}}";
        private static readonly string[] Resources =
        {
            "route-data-proxy/actual/",
            "route-data-proxy/combined/",
            "route-data-proxy/"
        };

        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;
        private OperationalAssessmentRouteDataManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new AssessmentRecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentRouteDataManager("synthetic-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task ReadsTheCompleteDocumentFromTheExactEndpoint(int operation, bool asyncCall)
        {
            handler.Body = Document(operation);
            var result = await Read(operation, asyncCall, "one/two ?#&+%");

            Assert.That(result["extra"]["label"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)result["extra"]["label"], Is.EqualTo(IsoText));
            Assert.That((long)result["extra"]["large"], Is.EqualTo(3000000000L));
            Assert.That((int)result["extra"]["values"][0], Is.Zero);
            Assert.That((bool)result["extra"]["values"][1], Is.False);
            Assert.That(result["extra"]["values"][2].Type, Is.EqualTo(JTokenType.Null));
            Assert.That((string)result["extra"]["values"][3]["nested"], Is.EqualTo("opaque"));
            if (operation == 1)
            {
                Assert.That(((JObject)result["data"]["routes"]).Count, Is.EqualTo(2));
                Assert.That((bool)result["metadata"]["is_eligible"], Is.False);
                Assert.That((string)result["metadata"]["links"]["0"], Is.EqualTo("relative"));
                Assert.That((bool)result["data"]["savings"]["0"]["100"]["unknown"], Is.False);
            }
            else
            {
                Assert.That(result.Property("data"), Is.Null);
                Assert.That(((JArray)result["addresses"]).Count, Is.EqualTo(2));
                if (operation == 0)
                {
                    Assert.That((int)result["raw_track"][0][0], Is.Zero);
                    Assert.That((int)result["trip_time"], Is.Zero);
                }
                else
                {
                    Assert.That((string)result["parameters"]["unknown"]["label"], Is.EqualTo("keep"));
                    Assert.That((bool)result["is_unrouted"], Is.False);
                }
            }

            AssertRequest(operation, "one%2Ftwo%20%3F%23%26%2B%25");
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void InvalidIdentifiersDoNotSendRequests(int operation, bool asyncCall)
        {
            foreach (var id in new[] { null, "", " ", ".", ".." })
                Assert.CatchAsync<ArgumentException>(async () => await Read(operation, asyncCall, id));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase("null", false)]
        [TestCase("null", true)]
        [TestCase("[]", false)]
        [TestCase("\"text\"", true)]
        [TestCase("", false)]
        [TestCase("{", true)]
        public void NonObjectOrMalformedResponsesAreErrors(string body, bool asyncCall)
        {
            handler.Body = body;
            Assert.CatchAsync<JsonException>(async () => await Read(0, asyncCall, "one"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HttpFailuresAreNotSuccessfulDocuments(bool asyncCall)
        {
            handler.Body = Document(1);
            handler.Status = HttpStatusCode.NotFound;
            Assert.CatchAsync<HttpRequestException>(async () => await Read(1, asyncCall, "one"));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task CallableExamplesReturnOnlyCounts(int operation, bool asyncCall)
        {
            handler.Body = Document(operation);
            Assert.That(await Example(operation, asyncCall), Is.EqualTo(2));
            AssertRequest(operation, "one");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task ExamplesKeepMissingAndEmptyCollectionsDistinct(int operation)
        {
            handler.Body = "{}";
            Assert.That(await Example(operation, true), Is.Null);
            handler.Body = operation == 1 ? "{\"data\":{\"routes\":{}}}" : "{\"addresses\":[]}";
            Assert.That(await Example(operation, true), Is.Zero);
        }

        private void AssertRequest(int operation, string encodedId)
        {
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/" + Resources[operation] + encodedId));
            Assert.That(handler.Uri.Query, Is.Empty);
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Accept, Is.EqualTo("application/json"));
            Assert.That(handler.HasContent, Is.False);
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        private async Task<JObject> Read(int operation, bool asyncCall, string id)
        {
            switch (operation)
            {
                case 0:
                    return asyncCall ? await manager.GetActualRouteDataAsync(id) : manager.GetActualRouteData(id);
                case 1:
                    return asyncCall ? await manager.GetCombinedRouteDataAsync(id) : manager.GetCombinedRouteData(id);
                default:
                    return asyncCall ? await manager.GetRouteDataAsync(id) : manager.GetRouteData(id);
            }
        }

        private async Task<int?> Example(int operation, bool asyncCall)
        {
            switch (operation)
            {
                case 0:
                    return asyncCall ? await RouteDataExample.ActualAddressCountAsync(manager, "one")
                        : RouteDataExample.ActualAddressCount(manager, "one");
                case 1:
                    return asyncCall ? await RouteDataExample.CombinedScenarioCountAsync(manager, "one")
                        : RouteDataExample.CombinedScenarioCount(manager, "one");
                default:
                    return asyncCall ? await RouteDataExample.OptimizedAddressCountAsync(manager, "one")
                        : RouteDataExample.OptimizedAddressCount(manager, "one");
            }
        }

        private static string Document(int operation)
        {
            switch (operation)
            {
                case 0:
                    return "{\"addresses\":[{},{}],\"raw_track\":[[0,0]],\"trip_time\":0" + Extra;
                case 1:
                    return "{\"data\":{\"routes\":{\"0\":{},\"100\":{}},\"depots\":[],"
                        + "\"savings\":{\"0\":{\"100\":{\"unknown\":false}}}},"
                        + "\"metadata\":{\"is_eligible\":false,\"links\":{\"0\":\"relative\"}}" + Extra;
                default:
                    return "{\"addresses\":[{},{}],\"is_unrouted\":false,\"parameters\":{\"unknown\":{\"label\":\"keep\"}}" + Extra;
            }
        }
    }
}