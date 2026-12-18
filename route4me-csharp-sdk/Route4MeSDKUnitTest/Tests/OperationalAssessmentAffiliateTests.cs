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
    public class OperationalAssessmentAffiliateTests
    {
        private const string Item = "{\"user_id\":\"00042\",\"measurement\":0,\"company_name\":\"synthetic company\","
            + "\"phone_number\":\"+001234\",\"locale\":\"en\",\"first_name\":\"synthetic first\","
            + "\"last_name\":\"synthetic last\",\"timezone\":\"UTC\",\"website\":\"https://example.invalid\","
            + "\"email\":\"synthetic@example.invalid\",\"future\":true}";
        private const string RawId = "id /?+#%2F";
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;
        private OperationalAssessmentAffiliateManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentAffiliateManager("synthetic-oa-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task UsesVerifiedPathsAndPreservesAffiliateFields(int operation, bool asyncCall)
        {
            handler.Body = FullResponse(operation);
            var rows = await Read(operation, asyncCall);
            Assert.That(rows.Length, Is.EqualTo(1));
            Assert.That(rows[0].UserId, Is.EqualTo("00042"));
            Assert.That(rows[0].Measurement, Is.Zero);
            Assert.That(rows[0].CompanyName, Is.EqualTo("synthetic company"));
            Assert.That(rows[0].PhoneNumber, Is.EqualTo("+001234"));
            Assert.That(rows[0].Locale, Is.EqualTo("en"));
            Assert.That(rows[0].FirstName, Is.EqualTo("synthetic first"));
            Assert.That(rows[0].LastName, Is.EqualTo("synthetic last"));
            Assert.That(rows[0].Timezone, Is.EqualTo("UTC"));
            Assert.That(rows[0].Website, Is.EqualTo("https://example.invalid"));
            Assert.That(rows[0].Email, Is.EqualTo("synthetic@example.invalid"));
            var suffix = operation == 0 ? "" : operation == 1 ? "/active" : "/id%20%2F%3F%2B%23%252F";
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/user/affiliates" + suffix));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.HasContent, Is.False);
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-oa-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task SendsOnlyTheDocumentedListLimit(bool asyncCall)
        {
            handler.Body = "{\"data\":[]}";
            Assert.That(await Read(0, asyncCall, 500), Is.Empty);
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/user/affiliates?limit=500"));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public async Task MissingAndNullDataStayUnavailable(int operation, bool asyncCall)
        {
            foreach (var body in new[] { "{}", "{\"data\":null}" })
            {
                handler.Body = body;
                Assert.That(await Read(operation, asyncCall), Is.Null, body);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task EmptyListsRemainDistinctFromUnavailableData(int operation)
        {
            handler.Body = "{\"data\":[]}";
            Assert.That(await Read(operation, true), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OptionalItemValuesRemainNull(bool asyncCall)
        {
            handler.Body = "{\"data\":[{\"locale\":null,\"timezone\":null,\"phone_number\":null}]}";
            var rows = await Read(0, asyncCall);
            Assert.That(rows[0].Measurement, Is.Null);
            Assert.That(rows[0].UserId, Is.Null);
            Assert.That(rows[0].Locale, Is.Null);
            Assert.That(rows[0].Timezone, Is.Null);
            Assert.That(rows[0].PhoneNumber, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void RejectsTheWrongDataShape(int operation)
        {
            handler.Body = operation == 2 ? "{\"data\":[]}" : "{\"data\":{}}";
            Assert.CatchAsync<JsonException>(async () => await Read(operation, true));
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void RejectsHttpFailureWithASuccessShapedBody(int operation, bool asyncCall)
        {
            handler.Body = FullResponse(operation);
            handler.Status = HttpStatusCode.Forbidden;
            Assert.ThrowsAsync<HttpRequestException>(async () => await Read(operation, asyncCall));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RejectsUnusableRootBodies(bool asyncCall)
        {
            foreach (var body in new[] { "null", "not-json", "" })
            {
                handler.Body = body;
                Assert.CatchAsync<JsonException>(async () => await Read(0, asyncCall));
            }
        }

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(false, "")]
        [TestCase(true, "")]
        [TestCase(false, ".")]
        [TestCase(true, ".")]
        [TestCase(false, "..")]
        [TestCase(true, "..")]
        public void RejectsMissingOrNavigationalIdsBeforeSending(bool asyncCall, string id)
        {
            Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                if (asyncCall) await manager.GetAffiliateAsync(id);
                else manager.GetAffiliate(id);
            });
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(null)]
        [TestCase(" ")]
        public void RequiresAnOaKey(string key)
        {
            Assert.Throws<ArgumentException>(() => new OperationalAssessmentAffiliateManager(key));
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void HonorsPreCanceledRequests()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await manager.GetAffiliatesAsync(cancellationToken: cancellation.Token));
            }
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CallableExamplePrintsOnlyCountsAndAvailability(bool missing)
        {
            handler.ExampleBodies = !missing;
            using (var output = new StringWriter())
            {
                AffiliateReadExample.PrintCounts("synthetic-oa-key", "synthetic-id", output, 500);
                var count = missing ? "unavailable" : "1";
                var detail = missing ? "unavailable" : "available";
                Assert.That(output.ToString(), Is.EqualTo("Affiliates returned: " + count + Environment.NewLine
                    + "Active affiliates returned: " + count + Environment.NewLine
                    + "Affiliate detail: " + detail + Environment.NewLine));
            }
            Assert.That(handler.Calls, Is.EqualTo(3));
        }

        [Test]
        public void CallableExamplePropagatesFailureWithoutPrintingData()
        {
            handler.Status = HttpStatusCode.Forbidden;
            handler.Body = FullResponse(2);
            using (var output = new StringWriter())
            {
                Assert.Throws<HttpRequestException>(() =>
                    AffiliateReadExample.PrintCounts("synthetic-oa-key", "synthetic-id", output));
                Assert.That(output.ToString(), Is.Empty);
            }
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        private async Task<OperationalAssessmentAffiliate[]> Read(int operation, bool asyncCall, int? limit = null)
        {
            if (operation == 0)
                return (asyncCall ? await manager.GetAffiliatesAsync(limit) : manager.GetAffiliates(limit)).Data;
            if (operation == 1)
                return (asyncCall ? await manager.GetActiveAffiliatesAsync() : manager.GetActiveAffiliates()).Data;
            var response = asyncCall ? await manager.GetAffiliateAsync(RawId) : manager.GetAffiliate(RawId);
            return response.Data == null ? null : new[] { response.Data };
        }

        private static string FullResponse(int operation)
        {
            return "{\"data\":" + (operation == 2 ? Item : "[" + Item + "]") + ",\"future\":true}";
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool ExampleBodies { get; set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string ApiKey { get; private set; }
            public bool HasContent { get; private set; }
            public int Calls { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                ApiKey = string.Join(",", request.Headers.GetValues("x-api-key"));
                HasContent = request.Content != null;
                var body = ExampleBodies ? FullResponse(Uri.AbsolutePath.EndsWith("/synthetic-id") ? 2 : 0) : Body;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(body) });
            }
        }
    }
}