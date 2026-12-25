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
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class QueryPreparationContractTests
    {
        private readonly Dictionary<string, object> _previousClients = new Dictionary<string, object>();
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private CaptureHandler _handler;

        [SetUp]
        public void InstallTransport()
        {
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousClients.Clear();
                foreach (var origin in new[] { R4MEInfrastructureSettings.MainHost, new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority) })
                {
                    _previousClients.Add(origin, _cache[origin]);
                    _cache.Remove(origin);
                }
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                foreach (var previous in _previousClients)
                {
                    var testClient = _cache[previous.Key];
                    _cache.Remove(previous.Key);
                    if (previous.Value != null) _cache.Add(previous.Key, previous.Value);
                    if (testClient != null)
                        ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                }
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task DriverReviewQueryPreservesInitializedParameters(bool useAsync)
        {
            _handler.ResponseBody = "{\"data\":[{\"rating_id\":\"fixture-rating\",\"rating\":4}]}";
            var parameters = new DriverReviewParameters
            {
                Rating = 4,
                MemberId = 123,
                Start = "2026-01-01",
                End = "2026-01-31",
                Page = 2,
                PerPage = 5
            };
            parameters.ParametersCollection.Add("fixture_extra", "A & B");
            var manager = new DriveReviewManagerV5("unused");
            DriverReviewsResponse response;
            if (useAsync)
            {
                var result = await manager.GetDriverReviewListAsync(parameters);
                Assert.That(result.Item2, Is.Null);
                response = result.Item1;
            }
            else
            {
                response = manager.GetDriverReviewList(parameters, out var error);
                Assert.That(error, Is.Null);
            }

            AssertGetRequest(R4MEInfrastructureSettingsV5.DriverReview);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["rating"], Is.EqualTo("4"));
            Assert.That(query["member_id"], Is.EqualTo("123"));
            Assert.That(query["start"], Is.EqualTo("2026-01-01"));
            Assert.That(query["end"], Is.EqualTo("2026-01-31"));
            Assert.That(query["page"], Is.EqualTo("2"));
            Assert.That(query["per_page"], Is.EqualTo("5"));
            Assert.That(query["fixture_extra"], Is.EqualTo("A & B"));
            Assert.That(query["api_key"], Is.Null);
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(response, Is.Not.Null);
            Assert.That(response.Data, Has.Length.EqualTo(1));
            Assert.That(response.Data[0].RatingId, Is.EqualTo("fixture-rating"));
            Assert.That(response.Data[0].Rating, Is.EqualTo(4));
            AssertPreparationIsIdempotent(parameters);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task AddressGroupQueryPreservesInitializedParameters(bool useAsync)
        {
            _handler.ResponseBody = "[{\"group_id\":\"fixture group\",\"group_name\":\"Fixture\"}]";
            var parameters = new AddressBookGroupParameters
            {
                GroupId = "fixture group",
                Offset = 10,
                Limit = 5,
                Fields = new[] { "group_id", "group_name" },
                Filter = new AddressBookGroupFilterParameter { Query = "fixture", Display = "all" }
            };
            parameters.ParametersCollection.Add("fixture_extra", "A & B");
            var manager = new Route4MeManager("unused");
            AddressBookGroup[] response;
            if (useAsync)
            {
                var result = await manager.GetAddressBookGroupsAsync(parameters);
                Assert.That(result.Item2, Is.Empty);
                response = result.Item1;
            }
            else
            {
                response = manager.GetAddressBookGroups(parameters, out var error);
                Assert.That(error, Is.Empty);
            }

            AssertGetRequest(R4MEInfrastructureSettings.AddressBookGroup);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["group_id"], Is.EqualTo("fixture group"));
            Assert.That(query["offset"], Is.EqualTo("10"));
            Assert.That(query["limit"], Is.EqualTo("5"));
            Assert.That(query["fixture_extra"], Is.EqualTo("A & B"));
            Assert.That(query["api_key"], Is.EqualTo("unused"));
            // Fields and Filter are body data members; the inherited preparation has no CSV conversion.
            Assert.That(query["fields"], Is.Null);
            Assert.That(query["filter"], Is.Null);
            Assert.That(response, Has.Length.EqualTo(1));
            Assert.That(response[0].GroupId, Is.EqualTo("fixture group"));
            Assert.That(response[0].GroupName, Is.EqualTo("Fixture"));
            AssertPreparationIsIdempotent(parameters);
        }

        private static void AssertPreparationIsIdempotent(GenericParameters parameters)
        {
            var before = parameters.Serialize("unused");
            parameters.PrepareForSerialization();
            Assert.That(parameters.Serialize("unused"), Is.EqualTo(before));
        }

        private void AssertGetRequest(string endpoint)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(endpoint));
            Assert.That(_handler.HasContent, Is.False);
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string ResponseBody { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Authorization { get; private set; }
            public bool HasContent { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                HasContent = request.Content != null;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                });
            }
        }
    }
}