using System;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;

using Route4MeSDKLibrary.DataTypes.V5.OptimizationProfiles;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Facilities;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ResourceIdUrlTests
    {
        [TestCase("abc-123", "abc-123")]
        [TestCase("a/b %2F?#é", "a%2Fb%20%2F%3F%23%C3%A9")]
        [TestCase("profile%20name", "profile%20name")]
        [TestCase("a%2Fb%20%252F%3F%23%C3%A9", "a%2Fb%20%252F%3F%23%C3%A9")]
        [TestCase("100% done%2", "100%25%20done%252")]
        public async Task FacilityOperationsUseOnePathSegment(string id, string encoded)
        {
            var manager = new FacilityManagerV5("fixture-key");
            var collection = R4MEInfrastructureSettingsV5.Facilities;
            using (var transport = new InMemorySdkTransport(collection, "{}"))
            {
                manager.GetFacility(id, out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Get, 1);
                await manager.GetFacilityAsync(id);
                AssertRequest(transport, collection, encoded, HttpMethod.Get, 2);
                manager.UpdateFacility(id, new FacilityUpdateRequest(), out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Put, 3);
                await manager.UpdateFacilityAsync(id, new FacilityUpdateRequest());
                AssertRequest(transport, collection, encoded, HttpMethod.Put, 4);
            }
            using (var transport = new InMemorySdkTransport(collection, "[]"))
            {
                manager.DeleteFacility(id, out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Delete, 1);
                await manager.DeleteFacilityAsync(id);
                AssertRequest(transport, collection, encoded, HttpMethod.Delete, 2);
            }
        }

        [TestCase("abc-123", "abc-123")]
        [TestCase("a/b %2F?#é", "a%2Fb%20%2F%3F%23%C3%A9")]
        [TestCase("profile%20name", "profile%20name")]
        [TestCase("a%2Fb%20%252F%3F%23%C3%A9", "a%2Fb%20%252F%3F%23%C3%A9")]
        [TestCase("100% done%2", "100%25%20done%252")]
        public async Task ProfileOperationsUseOnePathSegment(string id, string encoded)
        {
            var manager = new OptimizationProfileManagerV5("fixture-key");
            var collection = R4MEInfrastructureSettingsV5.OptimizationProfiles;
            using (var transport = new InMemorySdkTransport(collection, "{\"data\":{},\"status\":true}"))
            {
                manager.GetOptimizationProfileById(id, out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Get, 1);
                await manager.GetOptimizationProfileByIdAsync(id);
                AssertRequest(transport, collection, encoded, HttpMethod.Get, 2);
                manager.UpdateOptimizationProfile(id, new OptimizationProfileCreateRequest(), out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Put, 3);
                await manager.UpdateOptimizationProfileAsync(id, new OptimizationProfileCreateRequest());
                AssertRequest(transport, collection, encoded, HttpMethod.Put, 4);
                manager.DeleteOptimizationProfile(id, out _);
                AssertRequest(transport, collection, encoded, HttpMethod.Delete, 5);
                await manager.DeleteOptimizationProfileAsync(id);
                AssertRequest(transport, collection, encoded, HttpMethod.Delete, 6);
            }
        }

        [TestCase(".")]
        [TestCase("..")]
        [TestCase("%2e")]
        [TestCase(".%2E")]
        public void RelativePathSegmentsAreRejectedBeforeSending(string id)
        {
            var facilities = new FacilityManagerV5("fixture-key");
            var profiles = new OptimizationProfileManagerV5("fixture-key");
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettingsV5.Facilities, "{}"))
            {
                Assert.Throws<ArgumentException>(() => facilities.GetFacility(id, out _));
                Assert.ThrowsAsync<ArgumentException>(async () => { await profiles.GetOptimizationProfileByIdAsync(id); });
                Assert.That(transport.RequestCount, Is.Zero);
            }
        }

        private static void AssertRequest(InMemorySdkTransport transport, string collection, string encoded, HttpMethod method, int count)
        {
            Assert.That(transport.RequestCount, Is.EqualTo(count));
            Assert.That(transport.Method, Is.EqualTo(method));
            Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(collection + "/" + encoded));
            Assert.That(transport.RequestUri.GetComponents(UriComponents.Query, UriFormat.UriEscaped), Is.Empty);
            Assert.That(transport.RequestUri.Fragment, Is.Empty);
        }
    }
}
