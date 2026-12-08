using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DetectedRouteTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;
        private DetectedRouteManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new AssessmentRecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new DetectedRouteManager("synthetic-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ListsRoutesWithTheRequiredRangeAndPreservesFields(bool useAsync)
        {
            handler.Body = """
                {
                  "data":[
                    {"internal_route_id":"007A","detected_route_id":"detected-A","matched_route_id":"matched-A",
                     "route_name":"Sample","created_timestamp":3100000000,"match_timestamp":"raw value",
                     "route_time":15,"route_duration":37,"detected_route_start":3200000000,
                     "detected_route_duration":41,"trip_distance":4.25,"stops_count":2,"stops_detection_confidence":0.5,
                     "is_round_trip":false,"is_eligible":true,"vehicle_id":"001","vehicle_alias":"sample",
                     "vehicle_make":"make","vehicle_model":"model","vehicle_license_plate":"TEST",
                     "future_row":{"flags":[false,7]}},
                    {"internal_route_id":"002","matched_route_id":null,"match_timestamp":null}],
                  "future_page":[1,2]
                }
                """;
            var response = useAsync ? await manager.GetDetectedRoutesAsync(4000000000L, 0, 3300000000L)
                : manager.GetDetectedRoutes(4000000000L, 0, 3300000000L);
            AssertRequest("audit/members/4000000000/detected-routes?timestamp_from=0&timestamp_to=3300000000");
            Assert.That(response.Data.Length, Is.EqualTo(2));
            Assert.That((int)response.AdditionalProperties["future_page"][1], Is.EqualTo(2));

            var row = response.Data[0];
            Assert.That(row.InternalRouteId, Is.EqualTo("007A"));
            Assert.That(row.DetectedRouteId, Is.EqualTo("detected-A"));
            Assert.That(row.MatchedRouteId, Is.EqualTo("matched-A"));
            Assert.That(row.RouteName, Is.EqualTo("Sample"));
            Assert.That(row.CreatedTimestamp, Is.EqualTo(3100000000L));
            Assert.That(row.MatchTimestamp, Is.EqualTo("raw value"));
            Assert.That(row.RouteTime, Is.EqualTo(15));
            Assert.That(row.RouteDuration, Is.EqualTo(37));
            Assert.That(row.DetectedRouteStart, Is.EqualTo(3200000000L));
            Assert.That(row.DetectedRouteDuration, Is.EqualTo(41));
            Assert.That(row.TripDistance, Is.EqualTo(4.25));
            Assert.That(row.StopsCount, Is.EqualTo(2));
            Assert.That(row.StopsDetectionConfidence, Is.EqualTo(0.5));
            Assert.That(row.IsRoundTrip, Is.False);
            Assert.That(row.IsEligible, Is.True);
            Assert.That(row.VehicleId, Is.EqualTo("001"));
            Assert.That(row.VehicleAlias, Is.EqualTo("sample"));
            Assert.That(row.VehicleMake, Is.EqualTo("make"));
            Assert.That(row.VehicleModel, Is.EqualTo("model"));
            Assert.That(row.VehicleLicensePlate, Is.EqualTo("TEST"));
            Assert.That((bool)row.AdditionalProperties["future_row"]["flags"][0], Is.False);
            Assert.That(response.Data[1].InternalRouteId, Is.EqualTo("002"));
            Assert.That(response.Data[1].MatchedRouteId, Is.Null);
            Assert.That(response.Data[1].MatchTimestamp, Is.Null);
            Assert.That(response.Data[1].IsEligible, Is.Null);
            Assert.That(response.Data[1].TripDistance, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task DetailEscapesTheOpaqueIdAndPreservesEveryRow(bool useAsync)
        {
            handler.Body = """{"data":[{"internal_route_id":"a/b ?#","route_name":"first"},{"route_name":"second"}]}""";
            var response = useAsync ? await manager.GetDetectedRouteAsync(17, "a/b ?#")
                : manager.GetDetectedRoute(17, "a/b ?#");
            AssertRequest("audit/members/17/detected-routes/a%2Fb%20%3F%23");
            Assert.That(response.Data.Length, Is.EqualTo(2));
            Assert.That(response.Data[0].InternalRouteId, Is.EqualTo("a/b ?#"));
            Assert.That(response.Data[0].RouteName, Is.EqualTo("first"));
            Assert.That(response.Data[1].RouteName, Is.EqualTo("second"));
        }

        [TestCase(null, null, "")]
        [TestCase(0L, null, "?timestamp_from=0")]
        [TestCase(null, 4100000000L, "?timestamp_to=4100000000")]
        [TestCase(5000000000L, 4000000000L, "?timestamp_from=5000000000&timestamp_to=4000000000")]
        public void DetailSendsOnlySuppliedBounds(long? from, long? to, string expectedQuery)
        {
            handler.Body = """{"data":[]}""";
            var response = manager.GetDetectedRoute(7, "00042", from, to);
            AssertRequest("audit/members/7/detected-routes/00042" + expectedQuery);
            Assert.That(response.Data, Is.Empty);
        }

        [Test]
        public void OmittedDataRemainsAbsent()
        {
            handler.Body = """{"future_field":true}""";
            var response = manager.GetDetectedRoutes(7, 0, 0);
            Assert.That(response.Data, Is.Null);
            Assert.That((bool)response.AdditionalProperties["future_field"], Is.True);
        }

        [TestCase(null)]
        [TestCase(" ")]
        [TestCase(".")]
        [TestCase("..")]
        public void RejectsMissingOrDotPathSegments(string id)
        {
            Assert.Throws<ArgumentException>(() => manager.GetDetectedRoute(7, id));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(false, HttpStatusCode.Redirect)]
        [TestCase(true, HttpStatusCode.NotFound)]
        public void ReportsHttpFailuresBeforeParsingTheBody(bool detail, HttpStatusCode status)
        {
            handler.Status = status;
            handler.Body = "not JSON";
            Assert.Throws<HttpRequestException>(() =>
            {
                if (detail) manager.GetDetectedRoute(7, "abc");
                else manager.GetDetectedRoutes(7, 0, 1);
            });
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void RejectsAnObjectInPlaceOfTheDetailArray()
        {
            handler.Body = """{"data":{"internal_route_id":"abc"}}""";
            Assert.Throws<JsonSerializationException>(() => manager.GetDetectedRoute(7, "abc"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BothReadsHonorCallerCancellation(bool detail)
        {
            var cancelled = new CancellationToken(canceled: true);
            Assert.CatchAsync<OperationCanceledException>(async () =>
            {
                if (detail) await manager.GetDetectedRouteAsync(7, "abc", cancellationToken: cancelled);
                else await manager.GetDetectedRoutesAsync(7, 0, 1, cancelled);
            });
            Assert.That(handler.Calls, Is.Zero);
        }

        private void AssertRequest(string relativePath)
        {
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/" + relativePath));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }
    }
}
