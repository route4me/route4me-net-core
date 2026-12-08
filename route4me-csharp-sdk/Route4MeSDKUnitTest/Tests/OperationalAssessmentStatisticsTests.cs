using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes;

using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OperationalAssessmentStatisticsTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;

        [SetUp]
        public void SetUp()
        {
            handler = new RecordingHandler();
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            handler.Dispose();
        }

        [TestCase("gps-track/received", false)]
        [TestCase("gps-track/received", true)]
        [TestCase("analysis-session/created", false)]
        [TestCase("analysis-session/created", true)]
        [TestCase("depot/detected", false)]
        [TestCase("depot/detected", true)]
        [TestCase("route/created", false)]
        [TestCase("route/created", true)]
        [TestCase("route-destination/created", false)]
        [TestCase("route-destination/created", true)]
        [TestCase("stop/detected", false)]
        [TestCase("stop/detected", true)]
        [TestCase("telematic-connection/created", false)]
        [TestCase("telematic-connection/created", true)]
        public async Task ReadsExactResourceAndCommonFilters(string resource, bool asyncCall)
        {
            handler.Body = "{\"data\":[{\"counter\":3000000000,\"time\":\"2026-12-01T01:02:03.123456789+03:00\",\"member_id\":\"001\"}]}";
            var query = new OperationalAssessmentStatisticsQuery(0, 3000000000L)
            {
                GroupPeriod = "1h",
                FilterName = "member_id",
                FilterValue = "member /?&#é"
            };
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
            {
                var rows = await Read(manager, resource, query, asyncCall);
                Assert.That(rows.Length, Is.EqualTo(1));
                Assert.That(rows[0].Counter, Is.EqualTo(3000000000L));
                Assert.That(rows[0].Time, Is.EqualTo("2026-12-01T01:02:03.123456789+03:00"));
                Assert.That(rows[0].AdditionalFields["member_id"].Type, Is.EqualTo(JTokenType.String));
                Assert.That(rows[0].AdditionalFields["member_id"].Value<string>(), Is.EqualTo("001"));
            }
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/statistics/" + resource
                + "/count-grouped?from_ts=0&trim_ts=3000000000&group_period=1h&filter_name=member_id&filter_value=member%20%2F%3F%26%23%C3%A9"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.HasContent, Is.False);
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-oa-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
            Assert.That(query.FilterValue, Is.EqualTo("member /?&#é"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OmitsUnsetOptionsAndUsesInvariantTimestamps(bool asyncCall)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NegativeSign = "negative";
            try
            {
                CultureInfo.CurrentCulture = culture;
                using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                    await Read(manager, "depot/detected", new OperationalAssessmentStatisticsQuery(-1, 0), asyncCall);
                Assert.That(handler.Uri.Query, Is.EqualTo("?from_ts=-1&trim_ts=0"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PreservesExplicitEmptyOptions(bool asyncCall)
        {
            var query = new OperationalAssessmentStatisticsQuery(1, 2)
            {
                GroupPeriod = "",
                FilterName = "",
                FilterValue = ""
            };
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
            {
                if (asyncCall) await manager.GetDepotDetectionStatisticsAsync(query, "", "");
                else manager.GetDepotDetectionStatistics(query, "", "");
            }
            Assert.That(handler.Uri.Query, Is.EqualTo("?from_ts=1&trim_ts=2&group_period=&filter_name=&filter_value=&group_field=&distinct="));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SendsDepotSpecificOptions(bool asyncCall)
        {
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
            {
                var query = new OperationalAssessmentStatisticsQuery(1, 2);
                if (asyncCall) await manager.GetDepotDetectionStatisticsAsync(query, "device_id", "false");
                else manager.GetDepotDetectionStatistics(query, "device_id", "false");
            }
            Assert.That(handler.Uri.Query, Is.EqualTo("?from_ts=1&trim_ts=2&group_field=device_id&distinct=false"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SendsRouteSpecificAlgorithmAsOpaqueValue(bool asyncCall)
        {
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
            {
                var query = new OperationalAssessmentStatisticsQuery(1, 2);
                if (asyncCall) await manager.GetRouteCreationStatisticsAsync(query, "future/type & name");
                else manager.GetRouteCreationStatistics(query, "future/type & name");
            }
            Assert.That(handler.Uri.Query, Is.EqualTo("?from_ts=1&trim_ts=2&algorithm_type=future%2Ftype%20%26%20name"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PreservesEmptyResults(bool asyncCall)
        {
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                Assert.That(await Read(manager, "depot/detected", new OperationalAssessmentStatisticsQuery(0, 1), asyncCall), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task DistinguishesMissingValuesFromZero(bool asyncCall)
        {
            handler.Body = "{\"data\":[{}, {\"counter\":0,\"time\":null}]}";
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
            {
                var rows = await Read(manager, "depot/detected", new OperationalAssessmentStatisticsQuery(0, 1), asyncCall);
                Assert.That(rows[0].Counter, Is.Null);
                Assert.That(rows[0].Time, Is.Null);
                Assert.That(rows[1].Counter, Is.Zero);
                Assert.That(rows[1].Time, Is.Null);
            }
        }

        [TestCase("null", false)]
        [TestCase("null", true)]
        [TestCase("{}", false)]
        [TestCase("{}", true)]
        [TestCase("{\"data\":null}", false)]
        [TestCase("{\"data\":null}", true)]
        [TestCase("not JSON", false)]
        [TestCase("not JSON", true)]
        [TestCase("{\"data\":[{\"counter\":\"not a count\"}]}", false)]
        [TestCase("{\"data\":[{\"counter\":\"not a count\"}]}", true)]
        public void RejectsUnusableResponses(string body, bool asyncCall)
        {
            handler.Body = body;
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                Assert.CatchAsync<JsonException>(async () => { await Read(manager, "depot/detected", new OperationalAssessmentStatisticsQuery(0, 1), asyncCall); });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RejectsHttpErrorsEvenWithUsableData(bool asyncCall)
        {
            handler.Status = HttpStatusCode.BadRequest;
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                Assert.ThrowsAsync<HttpRequestException>(async () => { await Read(manager, "depot/detected", new OperationalAssessmentStatisticsQuery(0, 1), asyncCall); });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RejectsNullQueryBeforeSending(bool asyncCall)
        {
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                Assert.ThrowsAsync<ArgumentNullException>(async () => { await Read(manager, "depot/detected", null, asyncCall); });
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void HonorsCancellationBeforeSending()
        {
            using (var manager = new OperationalAssessmentStatisticsManager("synthetic-oa-key"))
                Assert.CatchAsync<OperationCanceledException>(async () =>
                {
                    await manager.GetDepotDetectionStatisticsAsync(new OperationalAssessmentStatisticsQuery(0, 1),
                        cancellationToken: new CancellationToken(true));
                });
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void ExamplePrintsOnlySevenBucketCounts()
        {
            handler.Body = "{\"data\":[{\"counter\":123456,\"time\":\"private-time-label\",\"member_id\":\"private-member\"}]}";
            using (var output = new StringWriter(CultureInfo.InvariantCulture))
            {
                StatisticsExample.PrintBucketCounts("synthetic-oa-key", new OperationalAssessmentStatisticsQuery(0, 1), output);
                Assert.That(output.ToString(), Is.EqualTo(string.Join(Environment.NewLine, new[]
                {
                    "GPS track buckets: 1", "Analysis session buckets: 1", "Detected depot buckets: 1",
                    "Created route buckets: 1", "Route destination buckets: 1", "Detected stop buckets: 1",
                    "Telematics connection buckets: 1", ""
                })));
            }
            Assert.That(handler.Calls, Is.EqualTo(7));
        }

        [Test]
        public void ExampleDoesNotPrintFailedResponse()
        {
            handler.Status = HttpStatusCode.BadRequest;
            handler.Body = "private-response";
            using (var output = new StringWriter(CultureInfo.InvariantCulture))
            {
                Assert.Throws<HttpRequestException>(() => StatisticsExample.PrintBucketCounts("synthetic-oa-key",
                    new OperationalAssessmentStatisticsQuery(0, 1), output));
                Assert.That(output.ToString(), Is.Empty);
            }
        }

        private static async Task<OperationalAssessmentCount[]> Read(OperationalAssessmentStatisticsManager manager,
            string resource, OperationalAssessmentStatisticsQuery query, bool asyncCall)
        {
            switch (resource)
            {
                case "gps-track/received":
                    return asyncCall ? await manager.GetGpsTrackStatisticsAsync(query) : manager.GetGpsTrackStatistics(query);
                case "analysis-session/created":
                    return asyncCall ? await manager.GetAnalysisSessionStatisticsAsync(query) : manager.GetAnalysisSessionStatistics(query);
                case "depot/detected":
                    return asyncCall ? await manager.GetDepotDetectionStatisticsAsync(query) : manager.GetDepotDetectionStatistics(query);
                case "route/created":
                    return asyncCall ? await manager.GetRouteCreationStatisticsAsync(query) : manager.GetRouteCreationStatistics(query);
                case "route-destination/created":
                    return asyncCall ? await manager.GetRouteDestinationStatisticsAsync(query) : manager.GetRouteDestinationStatistics(query);
                case "stop/detected":
                    return asyncCall ? await manager.GetStopDetectionStatisticsAsync(query) : manager.GetStopDetectionStatistics(query);
                case "telematic-connection/created":
                    return asyncCall ? await manager.GetTelematicsConnectionStatisticsAsync(query) : manager.GetTelematicsConnectionStatistics(query);
                default:
                    throw new ArgumentException("Unknown test resource.", nameof(resource));
            }
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            internal string Body { get; set; } = "{\"data\":[]}";
            internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            internal int Calls { get; private set; }
            internal Uri Uri { get; private set; }
            internal HttpMethod Method { get; private set; }
            internal bool HasContent { get; private set; }
            internal string ApiKey { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                HasContent = request.Content != null;
                ApiKey = request.Headers.GetValues("x-api-key").Single();
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}