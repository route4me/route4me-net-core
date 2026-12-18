using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;
using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ScheduleCalendarRouteTests
    {
        private const string Day = "2026-10-20";
        private const string Counts = "{\"address_book\":{\"2026-10-20\":2},\"orders\":{\"2026-10-20\":3},\"routes_count\":{\"2026-10-20\":1}}";

        [TestCase(false, "route-42")]
        [TestCase(true, "route-42")]
        [TestCase(false, "R & +/?#%2F été")]
        [TestCase(true, "R & +/?#%2F été")]
        [TestCase(false, null)]
        [TestCase(true, null)]
        public async Task PreservesCalendarFiltersAndReadsDailyCounts(bool asyncCall, string routeId)
        {
            var parameters = new ScheduleCalendarQuery
            {
                RouteId = routeId,
                DateFromString = Day,
                DateToString = Day,
                ShowContacts = true,
                ShowOrders = true,
                RoutesCount = true
            };
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.ScheduleCalendar, Counts))
            {
                var result = await ReadCalendar(asyncCall, parameters);
                Assert.That(result.Item2, Is.Empty);
                Assert.That(result.Item1.AddressBook[Day], Is.EqualTo(2));
                Assert.That(result.Item1.Orders[Day], Is.EqualTo(3));
                Assert.That(result.Item1.RoutesCount[Day], Is.EqualTo(1));
                Assert.That(transport.RequestCount, Is.EqualTo(1));
                Assert.That(transport.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(transport.RequestUri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.ScheduleCalendar));
                var query = HttpUtility.ParseQueryString(transport.RequestUri.Query);
                Assert.That(query.GetValues("route_id"), Is.EqualTo(routeId == null ? null : new[] { routeId }));
                Assert.That(query["date_from_string"], Is.EqualTo(Day));
                Assert.That(query["date_to_string"], Is.EqualTo(Day));
                Assert.That(query["ab"], Is.EqualTo("1"));
                Assert.That(query["orders"], Is.EqualTo("1"));
                Assert.That(query["routes_count"], Is.EqualTo("1"));
            }
        }

        [Test]
        public void TypedAndExistingManualFiltersShareOneQueryEntry()
        {
            var parameters = new ScheduleCalendarQuery();
            parameters.ParametersCollection.Add("route_id", "manual");
            Assert.That(parameters.RouteId, Is.EqualTo("manual"));
            parameters.RouteId = "typed";
            Assert.That(HttpUtility.ParseQueryString(parameters.Serialize()).GetValues("route_id"), Is.EqualTo(new[] { "typed" }));
            parameters.RouteId = null;
            Assert.That(parameters.ParametersCollection.GetValues("route_id"), Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReturnsExistingErrorResultForAnUnsuccessfulRequest(bool asyncCall)
        {
            using (var transport = new InMemorySdkTransport(R4MEInfrastructureSettings.ScheduleCalendar, "{}", HttpStatusCode.BadRequest))
            {
                var result = await ReadCalendar(asyncCall, new ScheduleCalendarQuery { RouteId = "missing" });
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
                Assert.That(transport.RequestCount, Is.EqualTo(1));
            }
        }

        private static Task<Tuple<ScheduleCalendarResponse, string>> ReadCalendar(bool asyncCall, ScheduleCalendarQuery parameters)
        {
            var manager = new Route4MeManager("fixture");
            if (asyncCall) return manager.GetScheduleCalendarAsync(parameters);
            var calendar = manager.GetScheduleCalendar(parameters, out var error);
            return Task.FromResult(Tuple.Create(calendar, error));
        }
    }
}
