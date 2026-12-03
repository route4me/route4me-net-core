using System.Net;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class CommercialCapabilityTests
    {
        [TestCase(false, true, false, HttpStatusCode.OK, true)]
        [TestCase(true, true, false, HttpStatusCode.OK, true)]
        [TestCase(false, false, false, HttpStatusCode.OK, false)]
        [TestCase(true, false, false, HttpStatusCode.OK, false)]
        [TestCase(false, true, true, HttpStatusCode.OK, false)]
        [TestCase(true, true, true, HttpStatusCode.OK, false)]
        [TestCase(false, true, false, HttpStatusCode.BadRequest, false)]
        [TestCase(true, true, false, HttpStatusCode.BadRequest, false)]
        public async Task ReadsTypedCapabilityAndPreservesErrors(bool asynchronous, bool commercial, bool demo,
            HttpStatusCode status, bool expected)
        {
            var body = commercial ? "{\"commercial\":true}" : "{\"commercial\":false}";
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.MemberCapabilities, body, status))
            {
                var manager = new Route4MeManager("unused");
                string error;
                bool result;
                string account = demo ? "demo" : "member";
                if (asynchronous)
                {
                    var response = await manager.MemberHasCommercialCapabilityAsync(account, "demo");
                    result = response.Item1;
                    error = response.Item2;
                }
                else
                {
                    result = manager.MemberHasCommercialCapability(account, "demo", out error);
                }

                Assert.That(transport.RequestCount, Is.EqualTo(1));
                Assert.That(result, Is.EqualTo(expected));
                if (status == HttpStatusCode.OK)
                    Assert.That(error, Is.Null.Or.Empty);
                else
                    Assert.That(error, Is.Not.Null.And.Not.Empty);
            }
        }
    }
}