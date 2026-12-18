using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using NUnit.Framework;
using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKTest.Examples.OperationalAssessment;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class OperationalAssessmentApiKeyTests
    {
        private const string Session = "fixture-session";
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;
        private OperationalAssessmentApiKeyManager manager;

        [SetUp]
        public void SetUp()
        {
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentApiKeyManager(Session);
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsOnePageWithTheSessionHeader(bool asyncCall)
        {
            handler.Body = "{\"data\":[{\"api_key_id\":\"001\",\"owner_id\":\"002\",\"creator_id\":\"003\","
                + "\"public\":\"fixture-public\",\"private\":\"fixture-private\",\"ttl\":0,\"created_at\":4000000000,"
                + "\"is_active\":false}],\"metadata\":{\"offset\":0,\"limit\":5}}";
            var result = asyncCall ? await manager.GetApiKeysAsync(0, 5) : manager.GetApiKeys(0, 5);
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo("https://oa.route4me.com/api/v1/api_keys?offset=0&limit=5"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.HasBody, Is.False);
            Assert.That(handler.SessionHeader, Is.EqualTo(Session));
            Assert.That(handler.HasKeyHeader, Is.False);
            Assert.That(result.Metadata.Offset, Is.EqualTo(0));
            Assert.That(result.Metadata.Limit, Is.EqualTo(5));
            var record = result.Data.Single();
            Assert.That(record.ApiKeyId, Is.EqualTo("001"));
            Assert.That(record.OwnerId, Is.EqualTo("002"));
            Assert.That(record.CreatorId, Is.EqualTo("003"));
            Assert.That(record.PublicKey, Is.EqualTo("fixture-public"));
            Assert.That(record.PrivateKey, Is.EqualTo("fixture-private"));
            Assert.That(record.IsActive, Is.False);
            Assert.That(record.Ttl, Is.Zero);
            Assert.That(record.CreatedAt, Is.EqualTo(4000000000L));
        }

        [TestCase(null, null, "")]
        [TestCase(0L, null, "?offset=0")]
        [TestCase(null, 0L, "?limit=0")]
        [TestCase(4000000000L, null, "?offset=4000000000")]
        public void SendsOnlyProvidedPagingValues(long? offset, long? limit, string query)
        {
            var page = manager.GetApiKeys(offset, limit);
            Assert.That(handler.Uri.Query, Is.EqualTo(query));
            Assert.That(page.Data, Is.Empty);
            Assert.That(page.Metadata, Is.Null);
        }

        [TestCase(-1L, 1L)]
        [TestCase(0L, -1L)]
        public void RejectsNegativePagingBeforeSending(long offset, long limit)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.GetApiKeys(offset, limit));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(null)]
        [TestCase(" ")]
        [TestCase("broken\r\nvalue")]
        [TestCase("broken\0value")]
        public void RequiresUsableSessionHeader(string value)
        {
            Assert.Throws<ArgumentException>(() => new OperationalAssessmentApiKeyManager(value));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase("{}")]
        [TestCase("{\"data\":null}")]
        [TestCase("{\"data\":{}}")]
        [TestCase("null")]
        [TestCase("invalid")]
        public void RejectsInvalidResponseEnvelopes(string json)
        {
            handler.Body = json;
            Assert.Catch<JsonException>(() => manager.GetApiKeys());
        }

        [TestCase(HttpStatusCode.Forbidden)]
        [TestCase(HttpStatusCode.Redirect)]
        public void RequiresHttpSuccess(HttpStatusCode status)
        {
            handler.Status = status;
            Assert.Throws<HttpRequestException>(() => manager.GetApiKeys());
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void CancellationStopsTheRequest()
        {
            Assert.CatchAsync<OperationCanceledException>(async () =>
                await manager.GetApiKeysAsync(cancellationToken: new CancellationToken(true)));
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void ExampleWritesOnlyTheCount()
        {
            handler.Body = "{\"data\":[{\"private\":\"fixture-private\"}]}";
            using (var output = new StringWriter())
            {
                ApiKeyListExample.PrintCount(Session, output);
                Assert.That(output.ToString(), Is.EqualTo("1" + Environment.NewLine));
            }
            Assert.That(handler.Uri.Query, Is.EqualTo("?offset=0&limit=50"));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Body = "{\"data\":[]}";
            public HttpStatusCode Status = HttpStatusCode.OK;
            public int Calls;
            public Uri Uri;
            public HttpMethod Method;
            public bool HasBody;
            public string SessionHeader;
            public bool HasKeyHeader;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                Calls++;
                Uri = request.RequestUri;
                Method = request.Method;
                HasBody = request.Content != null;
                SessionHeader = request.Headers.GetValues("x-auth-token").Single();
                HasKeyHeader = request.Headers.Contains("x-api-key");
                return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
            }
        }
    }
}
