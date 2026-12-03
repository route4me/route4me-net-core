using System;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class LegacyVehicleDeleteTests
    {
        private const string VehicleId = "0123456789abcdef0123456789abcdef";

#pragma warning disable CS0618 // Regression coverage for callers of the legacy overloads.
        [TestCase(false, true)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(true, false)]
        public async Task DeleteUsesTheVehicleResource(bool asynchronous, bool validId)
        {
            var endpoint = R4MEInfrastructureSettings.Vehicle_V4;
            using (var transport = new InMemorySdkTransport(endpoint, "{\"vehicle_id\":\"" + VehicleId + "\"}"))
            {
                var manager = new Route4MeManager("unused");
                var parameters = new VehicleParameters { VehicleId = validId ? VehicleId : "short" };
                VehicleV4Response vehicle;
                string error;
                if (asynchronous)
                {
                    var result = await manager.DeleteVehicleAsync(parameters);
                    vehicle = result.Item1;
                    error = result.Item2;
                }
                else
                {
                    vehicle = manager.DeleteVehicle(parameters, out error);
                }

                if (validId)
                {
                    Assert.That(transport.RequestCount, Is.EqualTo(1));
                    Assert.That(transport.Method, Is.EqualTo(HttpMethod.Delete));
                    Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint + "/" + VehicleId));
                    Assert.That(error, Is.Null.Or.Empty);
                    Assert.That(vehicle.VehicleId, Is.EqualTo(VehicleId));
                }
                else
                {
                    Assert.That(transport.RequestCount, Is.Zero);
                    Assert.That(vehicle, Is.Null);
                    Assert.That(error, Is.EqualTo("The vehicle ID is not specified"));
                }
            }
        }
#pragma warning restore CS0618
    }
}