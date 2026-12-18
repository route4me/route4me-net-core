using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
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
    public class DetectedDepotTests
    {
        private Func<HttpMessageHandler> previousFactory;
        private RecordingHandler handler;
        private DetectedDepotManager manager;

        [SetUp]
        public void SetUp()
        {
            handler = new RecordingHandler();
            previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new DetectedDepotManager("synthetic-key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previousFactory;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ListsFilteredDepots(bool asyncCall)
        {
            handler.Body = "{\"data\":[{\"detected_depot_id\":\"one\",\"depot\":[0,-3],\"metadata\":{\"algo_name\":\"sample\"}}]}";
            var depots = asyncCall ? await manager.GetDetectedDepotsAsync("member+1", "alg&2")
                : manager.GetDetectedDepots("member+1", "alg&2");
            Assert.That(depots.Length, Is.EqualTo(1));
            Assert.That(depots[0].DetectedDepotId, Is.EqualTo("one"));
            Assert.That(depots[0].Coordinates, Is.EqualTo(new double[] { 0, -3 }));
            Assert.That(depots[0].Metadata.AlgorithmName, Is.EqualTo("sample"));
            AssertRequest("https://oa.route4me.com/api/v1/depot/?member_id=member%2B1&algo_id=alg%262");
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadsOneDepotAndItsMetadata(bool asyncCall)
        {
            handler.Body = "{\"data\":{\"detected_depot_id\":\"one/two\",\"polygon\":[[1,2]],\"probability\":0.5},"
                + "\"metadata\":{\"algo_id\":\"abc\",\"algo_params\":{\"precision\":0.1}}}";
            var response = asyncCall ? await manager.GetDetectedDepotAsync("one/two") : manager.GetDetectedDepot("one/two");
            Assert.That(response.Data.Polygon[0], Is.EqualTo(new double[] { 1, 2 }));
            Assert.That(response.Data.Probability, Is.EqualTo(0.5));
            Assert.That(response.Metadata.AlgorithmId, Is.EqualTo("abc"));
            Assert.That((double)response.Metadata.AlgorithmParameters["precision"], Is.EqualTo(0.1));
            AssertRequest("https://oa.route4me.com/api/v1/depot/one%2Ftwo");
        }

        [Test]
        public void EmptyListIsPreservedWithoutAnAlgorithmFilter()
        {
            handler.Body = "{\"data\":[]}";
            Assert.That(manager.GetDetectedDepots("1"), Is.Empty);
            AssertRequest("https://oa.route4me.com/api/v1/depot/?member_id=1");
        }

        [TestCase(HttpStatusCode.Redirect)]
        [TestCase(HttpStatusCode.NotFound)]
        public void RejectsUnsuccessfulResponses(HttpStatusCode status)
        {
            handler.Status = status;
            Assert.Throws<HttpRequestException>(() => manager.GetDetectedDepot("1"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void MissingDataIsReported()
        {
            handler.Body = "{}";
            Assert.Throws<JsonSerializationException>(() => manager.GetDetectedDepots("1"));
        }

        [TestCase(".")]
        [TestCase("..")]
        public void RejectsInvalidIdsWithoutSendingARequest(string depotId)
        {
            Assert.Throws<ArgumentException>(() => manager.GetDetectedDepot(depotId));
            Assert.Throws<ArgumentException>(() => manager.GetDetectedDepots(" "));
            Assert.That(handler.Calls, Is.Zero);
        }

        private void AssertRequest(string expectedUri)
        {
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.Uri.AbsoluteUri, Is.EqualTo(expectedUri));
            Assert.That(handler.ApiKey, Is.EqualTo("synthetic-key"));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string ApiKey { get; private set; }
            public int Calls { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                Method = request.Method;
                Uri = request.RequestUri;
                ApiKey = request.Headers.GetValues("x-api-key").Single();
                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StringContent(Body, Encoding.UTF8, "application/json")
                });
            }
        }
    }
}
