using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AssessmentMonitoringTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;
        private AssessmentAnalysisManager manager;

        [SetUp]
        public void SetUp()
        {
            handler = new AssessmentRecordingHandler();
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new AssessmentAnalysisManager("synthetic-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsOneRequestedPageWithItsServiceCounts(bool asyncCall)
        {
            handler.Body = """
                {
                  "data": [
                    {"id":"A","account_id":"001","member_id":3000000000,"vehicles":2,"routes":15,
                     "gps":21,"gps_formatted":"21","distance_saving":12,"distance_saving_formatted":"12 mi",
                     "money_saving":1.05,"time_saving":9,"period_distance_saving":2.75,
                     "period_time_saving":4.5,"period_money_saving":0.25,"period_routes":3,
                     "period_vehicles":1,"period_gps":0,"period_gps_formatted":0,
                     "period_distance_saving_formatted":"2.75 mi","oa_report_url":"report",
                     "oa_routes_report_url":"routes","oa_period_routes_report_url":"period",
                     "first_name":"First","last_name":"Last","email":"person@example.invalid",
                     "company_name":"company","vendor":"vendor","vendor_company_name":"vco",
                     "affiliate_company_name":"affiliate","future_row":[false,7]},
                    {"id":"B","period_gps_formatted":"12K"}],
                  "recordsTotal":5000000000,"recordsFiltered":137,"future_page":{"hasMore":true}}
                """;

            var page = asyncCall ? await manager.GetAnalysisMonitoringAsync(25, 5, 3200000000L, 3300000000L)
                : manager.GetAnalysisMonitoring(25, 5, 3200000000L, 3300000000L);

            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo(
                "https://oa.route4me.com/api/v1/analysis/monitoring?start=25&length=5&ts_from=3200000000&ts_to=3300000000"));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(page.RecordsTotal, Is.EqualTo(5000000000L));
            Assert.That(page.RecordsFiltered, Is.EqualTo(137));
            Assert.That((bool)page.AdditionalProperties["future_page"]["hasMore"], Is.True);
            Assert.That(page.Data.Length, Is.EqualTo(2));

            var row = page.Data[0];
            Assert.That(row.Id, Is.EqualTo("A"));
            Assert.That(row.AccountId, Is.EqualTo("001"));
            Assert.That(row.MemberId, Is.EqualTo(3000000000L));
            Assert.That(row.FirstName, Is.EqualTo("First"));
            Assert.That(row.LastName, Is.EqualTo("Last"));
            Assert.That(row.Email, Is.EqualTo("person@example.invalid"));
            Assert.That(row.CompanyName, Is.EqualTo("company"));
            Assert.That(row.Vendor, Is.EqualTo("vendor"));
            Assert.That(row.VendorCompanyName, Is.EqualTo("vco"));
            Assert.That(row.AffiliateCompanyName, Is.EqualTo("affiliate"));
            Assert.That(row.Vehicles, Is.EqualTo(2));
            Assert.That(row.PeriodVehicles, Is.EqualTo(1));
            Assert.That(row.Routes, Is.EqualTo(15));
            Assert.That(row.PeriodRoutes, Is.EqualTo(3));
            Assert.That(row.Gps, Is.EqualTo(21));
            Assert.That(row.GpsFormatted, Is.EqualTo("21"));
            Assert.That(row.PeriodGps, Is.Zero);
            Assert.That(row.PeriodGpsFormatted.Type, Is.EqualTo(JTokenType.Integer));
            Assert.That((long)row.PeriodGpsFormatted, Is.Zero);
            Assert.That(row.DistanceSaving, Is.EqualTo(12));
            Assert.That(row.DistanceSavingFormatted, Is.EqualTo("12 mi"));
            Assert.That(row.PeriodDistanceSaving, Is.EqualTo(2.75m));
            Assert.That(row.PeriodDistanceSavingFormatted, Is.EqualTo("2.75 mi"));
            Assert.That(row.MoneySaving, Is.EqualTo(1.05m));
            Assert.That(row.PeriodMoneySaving, Is.EqualTo(0.25m));
            Assert.That(row.TimeSaving, Is.EqualTo(9));
            Assert.That(row.PeriodTimeSaving, Is.EqualTo(4.5m));
            Assert.That(row.OaReportUrl, Is.EqualTo("report"));
            Assert.That(row.OaRoutesReportUrl, Is.EqualTo("routes"));
            Assert.That(row.OaPeriodRoutesReportUrl, Is.EqualTo("period"));
            Assert.That((bool)row.AdditionalProperties["future_row"][0], Is.False);
            Assert.That(page.Data[1].Id, Is.EqualTo("B"));
            Assert.That(page.Data[1].PeriodGpsFormatted.Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)page.Data[1].PeriodGpsFormatted, Is.EqualTo("12K"));
            Assert.That(page.Data[1].MemberId, Is.Null);
        }

        [Test]
        public void EmptyPageKeepsZeroFilteredAndItsTotal()
        {
            handler.Body = "{\"data\":[],\"recordsTotal\":17,\"recordsFiltered\":0}";
            var page = manager.GetAnalysisMonitoring(0, 10, 0, 86400);
            Assert.That(page.Data, Is.Empty);
            Assert.That(page.RecordsTotal, Is.EqualTo(17));
            Assert.That(page.RecordsFiltered, Is.Zero);
            Assert.That(handler.Uri.Query, Is.EqualTo("?start=0&length=10&ts_from=0&ts_to=86400"));
        }

        [Test]
        public void OmittedResponsePropertiesRemainAbsent()
        {
            handler.Body = "{}";
            var page = manager.GetAnalysisMonitoring(0, 10, 0, 86400);
            Assert.That(page.Data, Is.Null);
            Assert.That(page.RecordsTotal, Is.Null);
            Assert.That(page.RecordsFiltered, Is.Null);
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.Forbidden)]
        public void ReportsHttpErrorBeforeParsingTheBody(HttpStatusCode status)
        {
            handler.Status = status;
            handler.Body = "not JSON";
            Assert.Throws<HttpRequestException>(() => manager.GetAnalysisMonitoring(0, 10, 0, 86400));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [TestCase("null")]
        [TestCase("{\"data\":{}}")]
        public void RejectsInvalidPageShape(string body)
        {
            handler.Body = body;
            Assert.Throws<JsonSerializationException>(() => manager.GetAnalysisMonitoring(0, 10, 0, 86400));
        }

        [Test]
        public void AsyncCallHonorsCancellation()
        {
            var cancelled = new CancellationToken(canceled: true);
            Assert.CatchAsync<OperationCanceledException>(
                async () => { await manager.GetAnalysisMonitoringAsync(0, 10, 0, 86400, cancelled); });
            Assert.That(handler.Calls, Is.Zero);
        }
    }
}
