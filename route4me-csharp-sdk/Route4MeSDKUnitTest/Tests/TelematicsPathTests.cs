using System;

using NUnit.Framework;

using Route4MeSDK;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class TelematicsPathTests
    {
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsCustomerNotifications, "/customers/42/notifications")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsOneTimeNotifications, "/one-time-notifications")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsMemberModules, "/user-activated-modules")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsMemberModuleId, "/user-activated-modules/42")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsMemberModuleVehicles, "/user-activated-modules/42/vehicles")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsMemberModuleVehicleId, "/user-activated-modules/42/vehicles/17")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsVendors, "/vendors")]
        [TestCase(R4MEInfrastructureSettingsV5.TelematicsVendorId, "/vendors/42")]
        public void ExpandedTemplateHasExpectedRequestPath(string template, string expectedPath)
        {
            var url = template.Replace("{customer_id}", "42").Replace("{module_id}", "42")
                .Replace("{vehicle_id}", "17").Replace("{vendor_id}", "42");
            var uri = new Uri(url);
            var host = new Uri(R4MEInfrastructureSettingsV5.StagingHost);

            Assert.That(uri.Authority, Is.EqualTo(host.Authority));
            Assert.That(uri.PathAndQuery, Is.EqualTo(host.AbsolutePath + expectedPath));
        }
    }
}