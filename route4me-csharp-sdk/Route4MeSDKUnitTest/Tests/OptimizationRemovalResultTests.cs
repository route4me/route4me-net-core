using System.Net;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OptimizationRemovalResultTests
    {
        [TestCase(false, "{\"status\":true,\"removed\":1}", HttpStatusCode.OK, true)]
        [TestCase(true, "{\"status\":true,\"removed\":1}", HttpStatusCode.OK, true)]
        [TestCase(false, "{\"status\":false,\"removed\":0}", HttpStatusCode.OK, false)]
        [TestCase(true, "{\"status\":false,\"removed\":0}", HttpStatusCode.OK, false)]
        [TestCase(false, "{}", HttpStatusCode.OK, false)]
        [TestCase(true, "{}", HttpStatusCode.OK, false)]
        [TestCase(false, "null", HttpStatusCode.OK, false)]
        [TestCase(true, "null", HttpStatusCode.OK, false)]
        [TestCase(false, "{\"errors\":[\"removal rejected\"]}", HttpStatusCode.BadRequest, false)]
        [TestCase(true, "{\"errors\":[\"removal rejected\"]}", HttpStatusCode.BadRequest, false)]
        public async Task ChecksRemovalStatusAndTransportError(bool asynchronous, string body, HttpStatusCode status,
            bool expected)
        {
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.ApiHost, body, status))
            {
                var manager = new Route4MeManager("unused");
                var ids = new[] { "0123456789abcdef0123456789abcdef" };
                string error;
                bool removed;
                if (asynchronous)
                {
                    var result = await manager.RemoveOptimizationAsync(ids);
                    removed = result.Item1;
                    error = result.Item2;
                }
                else
                {
                    removed = manager.RemoveOptimization(ids, out error);
                }

                Assert.That(transport.RequestCount, Is.EqualTo(1));
                Assert.That(removed, Is.EqualTo(expected));
                if (status == HttpStatusCode.BadRequest)
                    Assert.That(error, Does.Contain("removal rejected"));
            }
        }
    }
}