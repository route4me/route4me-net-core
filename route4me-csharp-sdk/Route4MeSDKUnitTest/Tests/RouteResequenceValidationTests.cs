using System.Collections.Generic;
using System.Net.Http;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteResequenceValidationTests
    {
#pragma warning disable CS0618 // Exercise the existing public overload used by legacy clients.
        [TestCase(null)]
        [TestCase("route_id")]
        [TestCase("disable_optimization")]
        [TestCase("optimize")]
        [TestCase("")]
        public void ValidatesRequiredKeysBeforeSending(string missingKey)
        {
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.RouteReoptimize, "{\"status\":true}"))
            {
                var parameters = new Dictionary<string, string>
                {
                    ["route_id"] = "sample-route",
                    ["disable_optimization"] = "1",
                    ["optimize"] = "Distance"
                };
                if (missingKey == null)
                    parameters = null;
                else if (missingKey.Length > 0)
                    parameters.Remove(missingKey);

                var manager = new Route4MeManager("unused");
                var success = manager.ResequenceReoptimizeRoute(parameters, out var error);
                if (missingKey == "")
                {
                    Assert.That(success, Is.True);
                    Assert.That(error, Is.Null.Or.Empty);
                    Assert.That(transport.RequestCount, Is.EqualTo(1));
                    Assert.That(transport.Method, Is.EqualTo(HttpMethod.Get));
                    var query = HttpUtility.ParseQueryString(transport.RequestUri.Query);
                    Assert.That(query["route_id"], Is.EqualTo("sample-route"));
                    Assert.That(query["disable_optimization"], Is.EqualTo("1"));
                    Assert.That(query["optimize"], Is.EqualTo("Distance"));
                }
                else
                {
                    Assert.That(success, Is.False);
                    Assert.That(transport.RequestCount, Is.Zero);
                    Assert.That(error, Is.EqualTo(missingKey == null ? "Route parameters are required." : "Missing route parameter: " + missingKey));
                }
            }
        }
#pragma warning restore CS0618
    }
}