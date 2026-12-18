using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

using NUnit.Framework;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OperationalAssessmentReportSettingsTests
    {
        private const string CompleteResponse = "{\"created_at\":4294967296,\"updated_at\":9007199254740993,"
            + "\"description\":\"2026-12-08T12:34:56.1234567Z\",\"report_settings\":{\"ID\":\"encoded-reference\"},"
            + "\"settings_id\":\"settings-one\",\"user_id\":\"user-one\",\"unknown\":{\"future\":true},"
            + "\"settings\":{\"miles_per_gallon\":8,\"stop_cost\":10,\"cost_per_accident\":8400,"
            + "\"member_id\":4294967297,\"service_time_per_hour\":10,\"metric_tons_of_co2_per_mile\":0.009071847,"
            + "\"drive_time_per_hour\":11,\"accidents_per_million_miles\":6.24,\"resource_base_pay\":19,"
            + "\"operating_cost_mile\":0.77,\"gallon_fuel_cost\":3.45,\"extra\":\"ignored\"}}";

        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;
        private OperationalAssessmentReportSettingsManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentReportSettingsManager("synthetic-oa-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsFlatSettingsWithHeaderAuthentication(bool asyncCall)
        {
            handler.Body = CompleteResponse;
            var result = await Read(asyncCall, "user /?+#&%2F");
            Assert.That(result.CreatedAt, Is.EqualTo(4294967296L));
            Assert.That(result.UpdatedAt, Is.EqualTo(9007199254740993L));
            Assert.That(result.Description, Is.EqualTo("2026-12-08T12:34:56.1234567Z"));
            Assert.That(result.ReportSettings.Id, Is.EqualTo("encoded-reference"));
            Assert.That(result.SettingsId, Is.EqualTo("settings-one"));
            Assert.That(result.UserId, Is.EqualTo("user-one"));
            Assert.That(result.Settings.MilesPerGallon, Is.EqualTo(8L));
            Assert.That(result.Settings.StopCost, Is.EqualTo(10L));
            Assert.That(result.Settings.CostPerAccident, Is.EqualTo(8400L));
            Assert.That(result.Settings.MemberId, Is.EqualTo(4294967297L));
            Assert.That(result.Settings.ServiceTimePerHour, Is.EqualTo(10L));
            Assert.That(result.Settings.MetricTonsOfCo2PerMile, Is.EqualTo(0.009071847m));
            Assert.That(result.Settings.DriveTimePerHour, Is.EqualTo(11L));
            Assert.That(result.Settings.AccidentsPerMillionMiles, Is.EqualTo(6.24m));
            Assert.That(result.Settings.ResourceBasePay, Is.EqualTo(19L));
            Assert.That(result.Settings.OperatingCostMile, Is.EqualTo(0.77m));
            Assert.That(result.Settings.GallonFuelCost, Is.EqualTo(3.45m));
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo(
                "https://oa.route4me.com/api/v1/report/settings/?user_id=user%20%2F%3F%2B%23%26%252F"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.HasContent, Is.False);
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-oa-key"));
            Assert.That(handler.Accept, Is.EqualTo("application/json"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [TestCase(false, "{}")]
        [TestCase(true, "{}")]
        [TestCase(false, "{\"created_at\":null,\"updated_at\":null,\"description\":null,\"report_settings\":null,\"settings\":null,\"settings_id\":null,\"user_id\":null}")]
        [TestCase(true, "{\"created_at\":null,\"updated_at\":null,\"description\":null,\"report_settings\":null,\"settings\":null,\"settings_id\":null,\"user_id\":null}")]
        public async Task OptionalFieldsRemainUnavailable(bool asyncCall, string body)
        {
            handler.Body = body;
            var result = await Read(asyncCall);
            Assert.That(result.CreatedAt, Is.Null);
            Assert.That(result.UpdatedAt, Is.Null);
            Assert.That(result.Description, Is.Null);
            Assert.That(result.ReportSettings, Is.Null);
            Assert.That(result.Settings, Is.Null);
            Assert.That(result.SettingsId, Is.Null);
            Assert.That(result.UserId, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ZeroValuesAreDistinctFromMissingNestedValues(bool asyncCall)
        {
            handler.Body = "{\"created_at\":0,\"updated_at\":0,\"report_settings\":{},"
                + "\"settings\":{\"member_id\":0,\"stop_cost\":0,\"gallon_fuel_cost\":0,\"operating_cost_mile\":null}}";
            var result = await Read(asyncCall);
            Assert.That(result.CreatedAt, Is.Zero);
            Assert.That(result.UpdatedAt, Is.Zero);
            Assert.That(result.ReportSettings.Id, Is.Null);
            Assert.That(result.Settings.MemberId, Is.Zero);
            Assert.That(result.Settings.StopCost, Is.Zero);
            Assert.That(result.Settings.GallonFuelCost, Is.Zero);
            Assert.That(result.Settings.OperatingCostMile, Is.Null);
            Assert.That(result.Settings.CostPerAccident, Is.Null);
            Assert.That(result.Settings.MilesPerGallon, Is.Null);
            Assert.That(result.Settings.MetricTonsOfCo2PerMile, Is.Null);
        }

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(false, "")]
        [TestCase(true, "")]
        [TestCase(false, " ")]
        [TestCase(true, " ")]
        public void RequiresAnExplicitUserIdWithoutSending(bool asyncCall, string userId)
        {
            Assert.ThrowsAsync<ArgumentException>(async () => await Read(asyncCall, userId));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(null)]
        [TestCase(" ")]
        public void RequiresAnOperationalAssessmentKey(string key)
        {
            Assert.Throws<ArgumentException>(() => new OperationalAssessmentReportSettingsManager(key));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(false, "null")]
        [TestCase(true, "null")]
        [TestCase(false, "[]")]
        [TestCase(true, "[]")]
        [TestCase(false, "not-json")]
        [TestCase(true, "not-json")]
        [TestCase(false, "")]
        [TestCase(true, "")]
        [TestCase(false, "{\"settings\":[]}")]
        [TestCase(true, "{\"settings\":[]}")]
        public void RejectsUnusableResponses(bool asyncCall, string body)
        {
            handler.Body = body;
            Assert.CatchAsync<JsonException>(async () => await Read(asyncCall));
        }

        [TestCase(false, HttpStatusCode.Redirect)]
        [TestCase(true, HttpStatusCode.Redirect)]
        [TestCase(false, HttpStatusCode.BadRequest)]
        [TestCase(true, HttpStatusCode.BadRequest)]
        public void RejectsHttpErrorsEvenWithAValidSettingsBody(bool asyncCall, HttpStatusCode status)
        {
            handler.Body = CompleteResponse;
            handler.Status = status;
            Assert.ThrowsAsync<HttpRequestException>(async () => await Read(asyncCall));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void HonorsPreCanceledRequests()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await manager.GetReportSettingsAsync("user-one", cancellation.Token));
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(CompleteResponse, "available")]
        [TestCase("{}", "unavailable")]
        public void CallableExamplePrintsAvailabilityOnly(string body, string expected)
        {
            handler.Body = body;
            using (var output = new StringWriter())
            {
                ReportSettingsExample.PrintAvailability("synthetic-oa-key", "user-one", output);
                Assert.That(output.ToString(), Is.EqualTo("Report settings: " + expected + Environment.NewLine));
            }
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void CallableExamplePropagatesFailureWithoutPrintingData()
        {
            handler.Status = HttpStatusCode.BadRequest;
            handler.Body = CompleteResponse;
            using (var output = new StringWriter())
            {
                Assert.Throws<HttpRequestException>(() =>
                    ReportSettingsExample.PrintAvailability("synthetic-oa-key", "user-one", output));
                Assert.That(output.ToString(), Is.Empty);
            }
        }

        private async Task<OperationalAssessmentReportSettings> Read(bool asyncCall, string userId = "user-one")
        {
            return asyncCall ? await manager.GetReportSettingsAsync(userId) : manager.GetReportSettings(userId);
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string ApiKey { get; private set; }
            public string Accept { get; private set; }
            public bool HasContent { get; private set; }
            public int Calls { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                ApiKey = string.Join(",", request.Headers.GetValues("x-api-key"));
                Accept = request.Headers.Accept.ToString();
                HasContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}