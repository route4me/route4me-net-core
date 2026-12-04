using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class DriverReviewResponseTests
    {
        private const string ReviewId = "fixture-review";
        private const string DateText = "2030-01-02T03:04:05.000Z";
        private const string Bare = "{\"rating_id\":\"fixture-review\",\"tracking_number\":\"fixture-tracking\",\"review\":\"2030-01-02T03:04:05.000Z\",\"rating\":0,\"added_at\":\"2030-01-02T03:04:05.000Z\"}";
        private static readonly string[] Boundaries =
        {
            "null", "{}", "{\"data\":null}",
            "{\"data\":" + Bare + ",\"rating_id\":\"shadow\",\"rating\":\"invalid\"}",
            "{\"rating_id\":\"shadow\",\"rating\":\"invalid\",\"data\":null}",
            "{\"status\":false,\"messages\":{\"error\":[\"fixture\"]},\"rating_id\":\"not-a-review\"}",
            "{\"messages\":{},\"rating_id\":\"not-a-review\"}",
            "true", "false", "{\"Data\":null}", "{\"data\":[]}", "{",
            "{\"data\":{\"rating_id\":\"fixture-review\",\"rating\":\"invalid\"}}",
            "{\"data\":" + Bare + "} {}", "{\"Data\":" + Bare + "}"
        };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.DriverReview).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;

        public static IEnumerable<TestCaseData> SuccessCases()
        {
            for (int operation = 0; operation < 4; operation++)
                foreach (bool useAsync in new[] { false, true })
                    foreach (bool facade in new[] { false, true })
                        foreach (bool wrapped in new[] { false, true })
                            foreach (bool connection in new[] { false, true })
                                yield return new TestCaseData(operation, useAsync, facade, wrapped, connection)
                                    .SetName($"Success_{operation}_{useAsync}_{facade}_{wrapped}_{connection}");
        }

        public static IEnumerable<TestCaseData> FailureCases()
        {
            for (int operation = 0; operation < 4; operation++)
                foreach (bool useAsync in new[] { false, true })
                    foreach (bool wrapped in new[] { false, true })
                        foreach (bool connection in new[] { false, true })
                            yield return new TestCaseData(operation, useAsync, wrapped, connection)
                                .SetName($"HttpFailure_{operation}_{useAsync}_{wrapped}_{connection}");
        }

        public static IEnumerable<TestCaseData> BoundaryCases()
        {
            for (int operation = 0; operation < 2; operation++)
                for (int scenario = 0; scenario < Boundaries.Length; scenario++)
                    yield return new TestCaseData(operation, scenario).SetName($"Baseline_{operation}_{scenario}");
        }

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClient = _cache[_origin];
                _cache.Remove(_origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }
            _handler.Dispose();
        }

        [TestCaseSource(nameof(SuccessCases))]
        public async Task PreservesBareAndWrappedReviews(int operation, bool useAsync, bool facade, bool wrapped, bool connection)
        {
            _handler.Json = wrapped ? "{\"data\":" + Bare + "}" : Bare;
            _handler.Connection = connection;
            // The unchanged public decoder is the before-fix baseline: bare fields never populated Data.
            Assert.That(ReadBaseline(Bare, operation == 0).Data, Is.Null);
            var result = await Invoke(operation, useAsync, facade);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1?.Data, Is.Not.Null);
            AssertReview(result.Item1.Data);
            var baseline = ReadBaseline("{\"data\":" + Bare + "}", operation == 0);
            Assert.That(result.Item1.Data.ParametersCollection == null, Is.EqualTo(baseline.Data.ParametersCollection == null));
            Assert.That(result.Item1.Data.ConvertBooleansToInteger, Is.EqualTo(baseline.Data.ConvertBooleansToInteger));
            AssertRequest(operation);
        }

        [TestCaseSource(nameof(FailureCases))]
        public async Task RejectsHttpErrorsBeforePromotingBareReviews(int operation, bool useAsync, bool wrapped, bool connection)
        {
            _handler.Json = wrapped ? "{\"data\":" + Bare + "}" : Bare;
            _handler.Connection = connection;
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Invoke(operation, useAsync, false);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2?.Status, Is.False);
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(BoundaryCases))]
        public async Task RetainsOriginalDecoderBehavior(int operation, int scenario)
        {
            _handler.Json = Boundaries[scenario];
            DriverReviewResponse baseline = null;
            bool failed = false;
            try
            {
                baseline = ReadBaseline(_handler.Json, operation == 0);
            }
            catch (Exception)
            {
                failed = true;
            }
            var result = await Invoke(operation, false, false);
            Assert.That(result.Item2 != null, Is.EqualTo(failed));
            if (failed)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
            }
            else
            {
                Assert.That(result.Item1 == null, Is.EqualTo(baseline == null));
                Assert.That(result.Item1?.Data == null, Is.EqualTo(baseline?.Data == null));
                if (baseline?.Data != null)
                {
                    Assert.That(result.Item1.Data.RatingId, Is.EqualTo(baseline.Data.RatingId));
                    Assert.That(result.Item1.Data.TrackingNumber, Is.EqualTo(baseline.Data.TrackingNumber));
                    Assert.That(result.Item1.Data.Review, Is.EqualTo(baseline.Data.Review));
                    Assert.That(result.Item1.Data.Rating, Is.EqualTo(baseline.Data.Rating));
                    Assert.That(result.Item1.Data.AddedAt, Is.EqualTo(baseline.Data.AddedAt));
                }
            }
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task BareNullFieldsUseOriginalDecoder(int operation)
        {
            _handler.Json = "{\"rating_id\":\"fixture-review\",\"tracking_number\":null,\"review\":null,\"rating\":null,\"added_at\":null}";
            var result = await Invoke(operation, false, false);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1?.Data, Is.Not.Null);
            Assert.That(result.Item1.Data.RatingId, Is.EqualTo(ReviewId));
            Assert.That(result.Item1.Data.TrackingNumber, Is.Null);
            Assert.That(result.Item1.Data.Review, Is.Null);
            Assert.That(result.Item1.Data.Rating, Is.Null);
            Assert.That(result.Item1.Data.AddedAt, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LeavesListResponseContractUnchanged(bool useAsync)
        {
            _handler.Json = "{\"data\":[" + Bare + "],\"simple_pagination\":{\"per_page\":1,\"current_page\":2},\"total\":[{\"type\":1,\"quantity\":3}]}";
            var manager = new DriveReviewManagerV5("unused");
            DriverReviewsResponse response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.GetDriverReviewListAsync(new DriverReviewParameters());
                response = result.Item1;
                error = result.Item2;
            }
            else response = manager.GetDriverReviewList(new DriverReviewParameters(), out error);
            Assert.That(error, Is.Null);
            Assert.That(response.Data.Length, Is.EqualTo(1));
            AssertReview(response.Data[0]);
            Assert.That(response.SimplePagination.CurrentPage, Is.EqualTo(2));
            Assert.That(response.Total[0].Quantity, Is.EqualTo(3));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/driver-reviews"));
            Assert.That(_handler.Body, Is.Null);
        }

        private static DriverReviewResponse ReadBaseline(string json, bool useNewtonJson)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return useNewtonJson ? stream.ReadObjectNew<DriverReviewResponse>() : stream.ReadObject<DriverReviewResponse>();
        }

        private static void AssertReview(DriverReview review)
        {
            Assert.That(review.RatingId, Is.EqualTo(ReviewId));
            Assert.That(review.TrackingNumber, Is.EqualTo("fixture-tracking"));
            Assert.That(review.Review, Is.EqualTo(DateText));
            Assert.That(review.Rating, Is.Zero);
            Assert.That(review.AddedAt, Is.EqualTo(DateText));
        }

        private async Task<Tuple<DriverReviewResponse, ResultResponse>> Invoke(int operation, bool useAsync, bool facade)
        {
            var query = new DriverReviewParameters { RatingId = ReviewId };
            var request = new DriverReview
            {
                RatingId = operation == 1 ? null : ReviewId,
                TrackingNumber = "caller-tracking",
                Review = "Caller review",
                Rating = 0
            };
            var method = operation == 2 ? HttpMethodType.Patch : HttpMethodType.Put;
            DriverReviewResponse response;
            ResultResponse error;
            if (facade)
            {
                var manager = new Route4MeManagerV5("unused");
                if (useAsync)
                {
                    if (operation == 0) return await manager.GetDriverReviewByIdAsync(query);
                    if (operation == 1) return await manager.CreateDriverReviewAsync(request);
                    return await manager.UpdateDriverReviewAsync(request, method);
                }
                if (operation == 0) response = manager.GetDriverReviewById(query, out error);
                else if (operation == 1) response = manager.CreateDriverReview(request, out error);
                else response = manager.UpdateDriverReview(request, method, out error);
            }
            else
            {
                var manager = new DriveReviewManagerV5("unused");
                if (useAsync)
                {
                    if (operation == 0) return await manager.GetDriverReviewByIdAsync(query);
                    if (operation == 1) return await manager.CreateDriverReviewAsync(request);
                    return await manager.UpdateDriverReviewAsync(request, method);
                }
                if (operation == 0) response = manager.GetDriverReviewById(query, out error);
                else if (operation == 1) response = manager.CreateDriverReview(request, out error);
                else response = manager.UpdateDriverReview(request, method, out error);
            }
            return Tuple.Create(response, error);
        }

        private void AssertRequest(int operation)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/driver-reviews" + (operation == 1 ? "" : "/" + ReviewId)));
            Assert.That(_handler.Uri.Query.TrimStart('?'), Is.Empty);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.Method, Is.EqualTo(operation == 0 ? HttpMethod.Get : operation == 1 ? HttpMethod.Post : operation == 2 ? new HttpMethod("PATCH") : HttpMethod.Put));
            if (operation == 0) Assert.That(_handler.Body, Is.Null);
            else
            {
                Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
                var body = JObject.Parse(_handler.Body);
                Assert.That(body.Count, Is.EqualTo(5));
                Assert.That((string)body["rating_id"], Is.EqualTo(operation == 1 ? null : ReviewId));
                Assert.That((string)body["tracking_number"], Is.EqualTo("caller-tracking"));
                Assert.That((string)body["review"], Is.EqualTo("Caller review"));
                Assert.That((double)body["rating"], Is.Zero);
                Assert.That(body["added_at"].Type, Is.EqualTo(JTokenType.Null));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OtherAsyncPatchCallersKeepTheirExistingMediaType(bool suppliedContent)
        {
            _handler.Json = "{}";
            using (var body = suppliedContent ? new StringContent("{}") : null)
            {
                var probe = new ExistingPatchCaller();
                await probe.Patch(body);
            }
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json-patch+json"));
            Assert.That(_handler.Method.Method, Is.EqualTo("PATCH"));
        }

        private sealed class ExistingPatchCaller : Route4MeManagerBase
        {
            public ExistingPatchCaller() : base("unused") { }

            public Task Patch(HttpContent content)
            {
                return GetJsonObjectFromAPIAsync<DriverReviewResponse>(
                    new Route4MeSDK.QueryTypes.GenericParameters(), R4MEInfrastructureSettingsV5.OptimizationProfiles,
                    HttpMethodType.Patch, content, false, false);
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Json { get; set; } = Bare;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public bool Connection { get; set; }
            public int Count { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Body { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Method = request.Method;
                Uri = request.RequestUri;
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                var bytes = Encoding.UTF8.GetBytes(Json);
                HttpContent content = Connection ? new HttpConnectionResponseContent(bytes) : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}