using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture, NonParallelizable]
    public class OperationalAssessmentDirectoryTests
    {
        private Func<HttpMessageHandler> originalFactory;
        private Capture handler;
        private OperationalAssessmentDirectoryManager manager;

        [SetUp]
        public void SetUp()
        {
            originalFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new Capture();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentDirectoryManager("offline-directory-key");
        }

        [TearDown]
        public void TearDown()
        {
            manager.Dispose();
            Route4MeConfig.HttpMessageHandlerFactory = originalFactory;
        }

        [TestCase("GetAdmins", "admins", false)]
        [TestCase("GetActiveAdmins", "admins/active", false)]
        [TestCase("GetAdmin", "admins/id%20%2F%2B%3F%23%25", true)]
        [TestCase("GetVendors", "vendors", false)]
        [TestCase("GetActiveVendors", "vendors/active", false)]
        [TestCase("GetVendor", "vendors/id%20%2F%2B%3F%23%25", true)]
        [TestCase("GetInactiveParticipants", "participants/non-active", false)]
        [TestCase("GetPlainParticipants", "participants/plain?offset=0&limit=9223372036854775807", false)]
        [TestCase("GetParticipant", "participants/id%20%2F%2B%3F%23%25", true)]
        public async Task ReadsDirectoryWithoutDroppingFields(string operation, string relativePath, bool item)
        {
            var row = new JObject { ["id"] = "000002", ["large"] = ulong.MaxValue, ["active"] = false, ["nullable"] = null };
            var reply = new JObject { ["data"] = item ? (JToken)row : new JArray(row), ["extra"] = new JArray("a", "a") };
            handler.Body = reply.ToString();
            foreach (var asyncCall in new[] { false, true }) {
                var result = await Read(operation, asyncCall);
                Assert.That(JToken.DeepEquals(result, reply), Is.True);
                Assert.That(handler.Address, Is.EqualTo("https://oa.route4me.com/api/v1/user/" + relativePath));
                Assert.That(handler.Key, Is.EqualTo("offline-directory-key"));
                Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(handler.HasBody, Is.False);
            }
            Assert.That(handler.Calls, Is.EqualTo(2));
        }

        [TestCase(null, null, "")]
        [TestCase(42L, null, "?offset=42")]
        [TestCase(null, 0L, "?limit=0")]
        public async Task OptionalParticipantPagination(long? offset, long? limit, string query)
        {
            await manager.GetPlainParticipantsAsync(offset, limit);
            Assert.That(handler.Address, Is.EqualTo("https://oa.route4me.com/api/v1/user/participants/plain" + query));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(".")]
        [TestCase("..")]
        [TestCase(null)]
        public void RejectsAmbiguousIdsBeforeSending(string id)
        {
            foreach (var operation in new[] { "GetParticipant", "GetAdmin", "GetVendor" })
                Assert.ThrowsAsync<ArgumentException>(async () => await Read(operation, true, id));
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void RejectsNegativePaginationWithoutSending()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.GetPlainParticipants(-1, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.GetPlainParticipants(null, -1));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase("{}")]
        [TestCase("{\"data\":null}")]
        [TestCase("{\"data\":{}}")]
        [TestCase("{\"errors\":[\"denied\"],\"data\":[]}")]
        [TestCase("not-json")]
        public void RejectsWrongListAndErrorEnvelopes(string reply)
        {
            handler.Body = reply;
            Assert.CatchAsync<JsonException>(async () => await manager.GetVendorsAsync());
        }

        [Test]
        public void RejectsWrongItemShapeAndHttpErrors()
        {
            handler.Body = "{\"data\":[]}";
            Assert.CatchAsync<JsonException>(async () => await manager.GetParticipantAsync("id"));
            handler.Status = HttpStatusCode.Redirect;
            Assert.ThrowsAsync<HttpRequestException>(async () => await manager.GetAdminsAsync());
            handler.Status = HttpStatusCode.Forbidden;
            Assert.ThrowsAsync<HttpRequestException>(async () => await manager.GetVendorsAsync());
            Assert.That(handler.Calls, Is.EqualTo(3));
        }

        [Test]
        public void ExampleReadsAllDirectoriesAndPrintsCountsOnly()
        {
            handler.Example = true;
            using (var output = new StringWriter()) {
                DirectoryReadExample.PrintCounts("offline-directory-key", "item", "item", "item", output);
                Assert.That(output.ToString(), Does.Contain("Vendors returned: 0").And.Not.Contain("private"));
            }
            Assert.That(handler.Calls, Is.EqualTo(9));
        }

        [Test]
        public void HonorsCancellation()
        {
            using (var source = new CancellationTokenSource()) {
                source.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () => await manager.GetActiveAdminsAsync(source.Token));
            }
        }

        private Task<JObject> Read(string operation, bool asyncCall, string id = "id /+?#%")
        {
            switch (operation) {
                case "GetAdmins": return asyncCall ? manager.GetAdminsAsync() : Task.FromResult(manager.GetAdmins());
                case "GetActiveAdmins": return asyncCall ? manager.GetActiveAdminsAsync() : Task.FromResult(manager.GetActiveAdmins());
                case "GetAdmin": return asyncCall ? manager.GetAdminAsync(id) : Task.FromResult(manager.GetAdmin(id));
                case "GetVendors": return asyncCall ? manager.GetVendorsAsync() : Task.FromResult(manager.GetVendors());
                case "GetActiveVendors": return asyncCall ? manager.GetActiveVendorsAsync() : Task.FromResult(manager.GetActiveVendors());
                case "GetVendor": return asyncCall ? manager.GetVendorAsync(id) : Task.FromResult(manager.GetVendor(id));
                case "GetInactiveParticipants": return asyncCall ? manager.GetInactiveParticipantsAsync() : Task.FromResult(manager.GetInactiveParticipants());
                case "GetPlainParticipants": return asyncCall ? manager.GetPlainParticipantsAsync(0, long.MaxValue) : Task.FromResult(manager.GetPlainParticipants(0, long.MaxValue));
                case "GetParticipant": return asyncCall ? manager.GetParticipantAsync(id) : Task.FromResult(manager.GetParticipant(id));
                default: throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

        private sealed class Capture : HttpMessageHandler
        {
            public string Body = "{\"data\":[]}";
            public HttpStatusCode Status = HttpStatusCode.OK;
            public string Address, Key;
            public HttpMethod Method;
            public bool HasBody, Example;
            public int Calls;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Address = request.RequestUri.AbsoluteUri;
                Method = request.Method;
                Key = string.Join(",", request.Headers.GetValues("x-api-key"));
                HasBody = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Example && request.RequestUri.AbsolutePath.EndsWith("/item", StringComparison.Ordinal) ? "{\"data\":{\"private\":true}}" : Body) });
            }
        }
    }
}
