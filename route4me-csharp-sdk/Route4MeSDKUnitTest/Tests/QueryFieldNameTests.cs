using System.Web;

using NUnit.Framework;

using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;
using Route4MeSDKLibrary.QueryTypes.V5.Orders;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class QueryFieldNameTests
    {
        [Test]
        public void OrderHistoryUsesTrackingNumber()
        {
            var request = new OrderHistoryParameters { TrackingNumber = "AB 123" };
            var fields = HttpUtility.ParseQueryString(request.Serialize("example"));

            Assert.That(fields["tracking_number"], Is.EqualTo("AB 123"));
        }

        [Test]
        public void ScheduleDeletionUsesWithRoutes()
        {
            var request = new DeleteScheduleParameters { WithRoutes = true };
            var fields = HttpUtility.ParseQueryString(request.Serialize("example"));

            Assert.That(fields["with-routes"], Is.EqualTo("1"));
        }

        [Test]
        public void RouteStatusHistoryUsesSortAndTimeRange()
        {
            var request = new RouteStatusHistoryParameters { OrderBy = "desc", Start = 10, End = 20 };
            var fields = HttpUtility.ParseQueryString(request.Serialize("example"));

            Assert.That(fields["order_by"], Is.EqualTo("desc"));
            Assert.That(fields["start"], Is.EqualTo("10"));
            Assert.That(fields["end"], Is.EqualTo("20"));
        }
    }
}