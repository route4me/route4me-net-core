using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Route4MeSDK.Examples;
using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture, NonParallelizable]
    public class AssessmentAnalysisReportTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private AssessmentRecordingHandler handler;
        private AssessmentAnalysisManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new AssessmentRecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new AssessmentAnalysisManager("example&key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase("report", false)]
        [TestCase("report", true)]
        [TestCase("member", false)]
        [TestCase("member", true)]
        [TestCase("original", false)]
        [TestCase("original", true)]
        [TestCase("analyzed", false)]
        [TestCase("analyzed", true)]
        public async Task ReadsFullObjectAtDocumentedResource(string operation, bool useAsync)
        {
            const string id = "r /&";
            var options = new AssessmentAnalysisOptions
            {
                ShowSavings = 0, ShowBusinessSummary = 1, ShowLocationAnalysisSummary = 2,
                ShowLocationAnalysis = -1, ShowDetailedRoutesAnalysis = 5000000000L
            };
            handler.Body = "{\"statistics\":{\"duration\":7000000000},\"future\":[null,\"2024-01-02T03:04:05Z\"]}";
            string resource;
            JObject result;
            switch (operation)
            {
                case "report":
                    resource = "report/r%20%2F%26?";
                    result = useAsync ? await manager.GetAnalysisReportAsync(id, options) : manager.GetAnalysisReport(id, options);
                    break;
                case "member":
                    resource = "summary?member_id=7000000000&from_ts=-1&trim_ts=6000000000&";
                    result = useAsync ? await manager.GetMemberAnalysisSummaryAsync(7000000000L, options, -1, 6000000000L)
                        : manager.GetMemberAnalysisSummary(7000000000L, options, -1, 6000000000L);
                    break;
                case "original":
                    resource = "summary/r%20%2F%26?from_ts=-1&trim_ts=6000000000&";
                    result = useAsync ? await manager.GetOriginalRouteAnalysisSummaryAsync(id, options, -1, 6000000000L)
                        : manager.GetOriginalRouteAnalysisSummary(id, options, -1, 6000000000L);
                    break;
                default:
                    resource = "route/r%20%2F%26?";
                    result = useAsync ? await manager.GetAnalyzedRouteSummaryAsync(id, options) : manager.GetAnalyzedRouteSummary(id, options);
                    break;
            }
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/analysis/" + resource
                + "show_savings=0&show_business_summary=1&show_location_analysis_summary=2&show_location_analysis=-1"
                + "&show_detailed_routes_analysis=5000000000&api_key=example%26key"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.Accept, Is.EqualTo(new[] { "application/json" }));
            Assert.That(handler.ApiKey, Is.Null);
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That((long)result["statistics"]["duration"], Is.EqualTo(7000000000L));
            Assert.That(result["future"][0].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(result["future"][1].Type, Is.EqualTo(JTokenType.String));
        }

        [TestCase(false, AssessmentReportFormat.Csv, "csv", "text/csv")]
        [TestCase(true, AssessmentReportFormat.Xls, "xls", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        public async Task StreamsComparisonWithoutClosingDestination(bool useAsync, AssessmentReportFormat format,
            string wireFormat, string mediaType)
        {
            handler.ResponseContent = new ByteArrayContent(new byte[] { 0, 255, 42 });
            using (var destination = new MemoryStream())
            {
                destination.WriteByte(17);
                if (useAsync) await manager.DownloadRoutesComparisonReportAsync("r /&", format, destination);
                else manager.DownloadRoutesComparisonReport("r /&", format, destination);
                destination.WriteByte(19);
                Assert.That(destination.ToArray(), Is.EqualTo(new byte[] { 17, 0, 255, 42, 19 }));
            }
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/analysis/"
                + "routes_comparison/r%20%2F%26/download/report?analyzed_route_id=r%20%2F%26&format=" + wireFormat));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.ApiKey, Is.EqualTo("example&key"));
            Assert.That(handler.Accept, Is.EqualTo(new[] { mediaType }));
        }

        [Test]
        public void OmittedOptionsDoNotLeakAcrossRequests()
        {
            manager.GetMemberAnalysisSummary(1, new AssessmentAnalysisOptions { ShowSavings = 0 });
            manager.GetAnalysisReport("report");
            Assert.That(handler.Uri.Query, Is.EqualTo("?api_key=example%26key"));
            manager.GetAnalysisMonitoring(0, 10, 1, 2);
            Assert.That(handler.ApiKey, Is.EqualTo("example&key"));
            Assert.That(handler.Uri.Query, Is.EqualTo("?start=0&length=10&ts_from=1&ts_to=2"));
        }

        [Test]
        public async Task CallableExampleReadsFourObjectsAndStreamsTheComparison()
        {
            using (var destination = new MemoryStream())
            {
                var result = await Route4MeExamples.ReadAssessmentAnalysisReportsAsync("example&key",
                    "report", 7, "original", "analyzed", destination);
                Assert.That(result.Count, Is.EqualTo(4));
                Assert.That(result["originalRoute"].Type, Is.EqualTo(JTokenType.Object));
                Assert.That(destination.Length, Is.EqualTo(2));
            }
            Assert.That(handler.Calls, Is.EqualTo(5));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase(".")]
        [TestCase("..")]
        public void RejectsEmptyOrRelativeIdsBeforeSending(string id)
        {
            Assert.Throws<ArgumentException>(() => manager.GetAnalysisReport(id));
            Assert.Throws<ArgumentException>(() => manager.DownloadRoutesComparisonReport(id, AssessmentReportFormat.Csv, Stream.Null));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(AssessmentReportFormat.Pdf)]
        [TestCase((AssessmentReportFormat)25)]
        public void RejectsUnsupportedComparisonFormat(AssessmentReportFormat format)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.DownloadRoutesComparisonReport("r", format, Stream.Null));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("{invalid")]
        public void RejectsInvalidReportBody(string body)
        {
            handler.Body = body;
            Assert.Catch<JsonException>(() => manager.GetMemberAnalysisSummary(1));
        }

        [Test]
        public void PreservesPublishedServiceErrorAndRecovers()
        {
            handler.Body = "{\"code\":\"argument.required\",\"error\":\"missing\",\"details\":{\"field\":\"id\"}}";
            var error = Assert.Throws<AssessmentAnalysisException>(() => manager.GetAnalysisReport("r"));
            Assert.That((string)error.Response["details"]["field"], Is.EqualTo("id"));
            handler.Body = "{}";
            Assert.That(manager.GetAnalyzedRouteSummary("r"), Is.Empty);
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.Forbidden)]
        public void HttpErrorsAreReportedBeforeParsingOrCopying(HttpStatusCode status)
        {
            handler.Status = status;
            handler.Body = "invalid";
            Assert.Throws<HttpRequestException>(() => manager.GetOriginalRouteAnalysisSummary("r"));
            using (var destination = new MemoryStream())
            {
                Assert.Throws<HttpRequestException>(() => manager.DownloadRoutesComparisonReport("r", AssessmentReportFormat.Csv, destination));
                Assert.That(destination.Length, Is.Zero);
            }
        }

        [Test]
        public void CanceledRequestsLeaveTheOutputUntouched()
        {
            var canceled = new CancellationToken(true);
            Assert.CatchAsync<OperationCanceledException>(() => manager.GetAnalysisReportAsync("r", cancellationToken: canceled));
            using (var destination = new MemoryStream())
            {
                Assert.CatchAsync<OperationCanceledException>(() => manager.DownloadRoutesComparisonReportAsync("r",
                    AssessmentReportFormat.Xls, destination, canceled));
                Assert.That(destination.Length, Is.Zero);
            }
        }
    }
}
