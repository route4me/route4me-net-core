using System.Threading.Tasks;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class InvalidVehicleUpdateTests
    {
#pragma warning disable CS0618 // Regression coverage for callers of the legacy overloads.
        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(false, "")]
        [TestCase(true, "")]
        [TestCase(false, "short")]
        [TestCase(true, "short")]
        public async Task ReturnsTheVehicleIdValidationError(bool asynchronous, string vehicleId)
        {
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.Vehicle_V4, "{}"))
            {
                var manager = new Route4MeManager("unused");
                var parameters = new VehicleV4Parameters();
                if (asynchronous)
                {
                    var task = manager.UpdateVehicleAsync(parameters, vehicleId);
                    Assert.That(task.IsCompleted, Is.True);
                    var result = await task;
                    Assert.That(result.Item1, Is.Null);
                    Assert.That(result.Item2, Is.EqualTo("The vehicle ID is not specified"));
                }
                else
                {
                    var vehicle = manager.UpdateVehicle(parameters, vehicleId, out var error);
                    Assert.That(vehicle, Is.Null);
                    Assert.That(error, Is.EqualTo("The vehicle ID is not specified"));
                }

                Assert.That(transport.RequestCount, Is.Zero);
            }
        }
#pragma warning restore CS0618
    }
}