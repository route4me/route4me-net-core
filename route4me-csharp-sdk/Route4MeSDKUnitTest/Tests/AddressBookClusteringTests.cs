using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes.V5.AddressBookContact;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AddressBookClusteringTests
    {
        private const string Flat = "{\"geohash\":\"fixture\",\"lat\":0,\"lng\":0,\"bbox\":[[0,-1.25],[2.5,0]],\"address_count\":3}";
        private const string Nested = "{\"cluster\":{\"geohash\":\"nested\",\"lat\":4.5,\"lng\":-6.25,\"bbox\":[[4,-7],[5,-6]]},\"address_count\":3}";
        private static readonly string[] Items =
        {
            Flat,
            Nested,
            "{\"geohash\":\"flat\",\"lat\":0,\"lng\":-8.5,\"bbox\":[],\"cluster\":{\"geohash\":\"nested\",\"lat\":4.5,\"lng\":-6.25},\"address_count\":3}",
            "{\"geohash\":null,\"lat\":null,\"lng\":null,\"bbox\":null,\"cluster\":{\"geohash\":\"nested\"},\"address_count\":3}",
            "{\"address_count\":3}"
        };
        private readonly string _origin = new Uri(R4MEInfrastructureSettingsV5.MainHost).GetLeftPart(UriPartial.Authority);
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> TypedCases() => Cases("Typed", 5, 4);
        public static IEnumerable<TestCaseData> WireCases() => Cases("Wire", 4, 4);
        public static IEnumerable<TestCaseData> MissingCases() => Cases("Missing", 4, 4);
        public static IEnumerable<TestCaseData> InvalidCases() => Cases("Invalid", 2, 4);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 4, 4);
        public static IEnumerable<TestCaseData> SerializationCases() => Cases("Serialization", 4, 3);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 3, 2);
        public static IEnumerable<TestCaseData> UnavailableCases() => Cases("Unavailable", 6, 2);
        public static IEnumerable<TestCaseData> PrecisionCases() => Cases("Precision", 4, 2);

        private static IEnumerable<TestCaseData> Cases(string group, int count, int modes)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < modes; mode++)
                    yield return new TestCaseData(scenario, mode).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "fixture-bearer");
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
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
                var client = _cache[_origin];
                _cache.Remove(_origin);
                if (_previousClient != null) _cache.Add(_origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
            foreach (var response in _handler.Responses) response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            _output.Dispose();
        }

        [TestCaseSource(nameof(TypedCases))]
        public async Task RetainsFlatAndNestedFieldsIndependently(int scenario, int mode)
        {
            _handler.Body = "{\"clusters\":[" + Items[scenario] + "],\"total\":8}";
            var result = await Read(mode);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1.Total, Is.EqualTo(8));
            Assert.That(result.Item1.Clusters, Has.Length.EqualTo(1));
            var item = result.Item1.Clusters[0];
            Assert.That(item.AddressCount, Is.EqualTo(3));
            if (scenario == 0)
            {
                Assert.That(item.GeoHash, Is.EqualTo("fixture"));
                Assert.That(item.Lat, Is.EqualTo(0));
                Assert.That(item.Lng, Is.EqualTo(0));
                Assert.That(item.BoundaryBox[0], Is.EqualTo(new[] { 0, -1.25 }));
                Assert.That(item.BoundaryBox[1], Is.EqualTo(new[] { 2.5, 0 }));
                Assert.That(item.Cluster, Is.Null);
            }
            else if (scenario == 2)
            {
                Assert.That(item.GeoHash, Is.EqualTo("flat"));
                Assert.That(item.Lat, Is.EqualTo(0));
                Assert.That(item.Lng, Is.EqualTo(-8.5));
                Assert.That(item.BoundaryBox, Is.Empty);
                Assert.That(item.Cluster.GeoHash, Is.EqualTo("nested"));
                Assert.That(item.Cluster.Lat, Is.EqualTo(4.5));
                Assert.That(item.Cluster.Lng, Is.EqualTo(-6.25));
            }
            else
            {
                Assert.That(item.GeoHash, Is.Null);
                Assert.That(item.Lat, Is.Null);
                Assert.That(item.Lng, Is.Null);
                Assert.That(item.BoundaryBox, Is.Null);
                if (scenario == 4) Assert.That(item.Cluster, Is.Null);
                else Assert.That(item.Cluster.GeoHash, Is.EqualTo("nested"));
                if (scenario == 1)
                {
                    Assert.That(item.Cluster.Lat, Is.EqualTo(4.5));
                    Assert.That(item.Cluster.Lng, Is.EqualTo(-6.25));
                    Assert.That(item.Cluster.BoundaryBox[0], Is.EqualTo(new[] { 4.0, -7.0 }));
                }
            }
            AssertWire(mode, 5);
        }

        [TestCaseSource(nameof(WireCases))]
        public async Task RealOverloadsPreserveMethodBodyAndAuthentication(int scenario, int mode)
        {
            _handler.Kind = scenario;
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var result = await Read(mode);
                Assert.That(result.Item2, Is.Null);
                Assert.That(result.Item1.Clusters[0].Lat, Is.EqualTo(0));
                AssertWire(mode, 5);
            }
            finally { CultureInfo.CurrentCulture = previousCulture; }
        }

        [TestCaseSource(nameof(MissingCases))]
        public async Task MissingNullAndEmptyRemainDistinct(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "{}", "{\"clusters\":null}", "{\"clusters\":[],\"total\":0}" }[scenario];
            var result = await Read(mode);
            Assert.That(result.Item2, Is.Null);
            if (scenario == 0) Assert.That(result.Item1, Is.Null);
            else if (scenario == 3)
            {
                Assert.That(result.Item1.Clusters, Is.Empty);
                Assert.That(result.Item1.Total, Is.EqualTo(0));
            }
            else
            {
                Assert.That(result.Item1.Clusters, Is.Null);
                Assert.That(result.Item1.Total, Is.Null);
            }
        }

        [TestCaseSource(nameof(InvalidCases))]
        public async Task InvalidRepliesKeepSdkErrors(int scenario, int mode)
        {
            _handler.Body = scenario == 0 ? "" : "{";
            var result = await Read(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpFailuresNeverBecomeSuccessfulClusters(int scenario, int mode)
        {
            _handler.Kind = scenario;
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Read(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(_handler.Count, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(SerializationCases))]
        public void SerializerPathsPreserveExistingFieldsAndNewZeroValues(int scenario, int mode)
        {
            if (scenario == 0)
            {
                var nested = new Cluster
                {
                    GeoHash = null,
                    Lat = 0,
                    Lng = 0
                };
                var current = new ClusterItem
                {
                    Cluster = nested,
                    AddressCount = 0
                };
                var previous = new OriginalClusterItem
                {
                    Cluster = nested,
                    AddressCount = 0
                };
                Assert.That(JToken.DeepEquals(JToken.Parse(Serialize(current, mode)), JToken.Parse(Serialize(previous, mode))), Is.True);
            }
            else if (scenario == 3)
            {
                var item = new ClusterItem
                {
                    Lat = 0,
                    Lng = 0
                };
                var json = JObject.Parse(Serialize(item, mode));
                Assert.That(json["lat"].Value<double>(), Is.EqualTo(0));
                Assert.That(json["lng"].Value<double>(), Is.EqualTo(0));
                Assert.That(json.Property("geohash"), Is.Null);
                Assert.That(json.Property("bbox"), Is.Null);
                var roundTrip = Deserialize<ClusterItem>(json.ToString(), mode);
                Assert.That(roundTrip.Lat, Is.EqualTo(0));
                Assert.That(roundTrip.Lng, Is.EqualTo(0));
            }
            else
            {
                var item = Deserialize<ClusterItem>(scenario == 1 ? Items[0] : Items[2], mode);
                Assert.That(item.Lat, Is.EqualTo(0));
                Assert.That(item.Lng, Is.EqualTo(scenario == 1 ? 0 : -8.5));
                var json = JObject.Parse(Serialize(item, mode));
                Assert.That(json["lat"].Value<double>(), Is.EqualTo(0));
                Assert.That(json["geohash"].Value<string>(), Is.EqualTo(scenario == 1 ? "fixture" : "flat"));
                var roundTrip = Deserialize<ClusterItem>(json.ToString(), mode);
                Assert.That(roundTrip.Lat, Is.EqualTo(item.Lat));
                Assert.That(roundTrip.Lng, Is.EqualTo(item.Lng));
                Assert.That(roundTrip.Cluster?.GeoHash, Is.EqualTo(item.Cluster?.GeoHash));
            }
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task CompiledExamplePrintsOnlyTheReturnedCount(int scenario, int mode)
        {
            int precision = new[] { 1, 5, 12 }[scenario];
            _handler.Body = scenario == 0 ? "{\"clusters\":[]}" : "{\"clusters\":[" + Flat + "]}";
            Assert.That(await AddressBookClusteringExample.RunAsync(precision, mode == 1), Is.Zero);
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Returned cluster entries: " + (scenario == 0 ? 0 : 1)));
            AssertWire(mode + 2, precision);
        }

        [TestCaseSource(nameof(UnavailableCases))]
        public async Task CompiledExampleDoesNotPresentUnavailableDataAsZero(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "{}", "{\"clusters\":null}", "{\"clusters\":[null]}", "{", "{\"clusters\":[]}" }[scenario];
            if (scenario == 5) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await AddressBookClusteringExample.RunAsync(5, mode == 1), Is.EqualTo(1));
            Assert.That(_output.ToString().Trim(), Is.EqualTo("Address cluster result unavailable."));
        }

        [TestCaseSource(nameof(PrecisionCases))]
        public async Task InvalidPrecisionMakesNoRequest(int scenario, int mode)
        {
            Assert.That(await AddressBookClusteringExample.RunAsync(new[] { 0, 13, int.MinValue, int.MaxValue }[scenario], mode == 1), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MissingKeyMakesNoRequest(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AddressBookClusteringExample.RunAsync(5, asynchronous), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        private static async Task<Tuple<AddressBookContactsClusteringResponse, ResultResponse>> Read(int mode)
        {
            var manager = new AddressBookContactsManagerV5("fixture-bearer");
            var query = new AddressBookParametersClustering { Display = "all" };
            var body = new AddressBookParametersClusteringBodyRequest { Clustering = new Clustering { Precision = 5 } };
            if (mode == 1) return await manager.GetAddressBookContactsClusteringAsync(query);
            if (mode == 3) return await manager.GetAddressBookContactsClusteringAsync(body);
            ResultResponse error;
            var response = mode == 0 ? manager.GetAddressBookContactsClustering(query, out error)
                : manager.GetAddressBookContactsClustering(body, out error);
            return Tuple.Create(response, error);
        }

        private void AssertWire(int mode, int precision)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(mode < 2 ? HttpMethod.Get : HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://wh.route4me.com/modules/api/v5.0/address-book/addresses/index/clustering"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture-bearer"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            if (mode < 2)
            {
                Assert.That(_handler.RequestBody, Is.Null);
                Assert.That(query["display"], Is.EqualTo("all"));
            }
            else
            {
                Assert.That(query.AllKeys.Where(key => key != null), Is.Empty);
                Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
                Assert.That(JToken.DeepEquals(JToken.Parse(_handler.RequestBody), JObject.Parse("{\"clustering\":{\"precision\":" + precision + "}}")), Is.True);
            }
        }

        private static string Serialize<T>(T value, int mode)
        {
            if (mode != 0) return JsonConvert.SerializeObject(value, Settings(mode));
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        private static T Deserialize<T>(string json, int mode)
        {
            if (mode != 0) return JsonConvert.DeserializeObject<T>(json, Settings(mode));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }

        private static JsonSerializerSettings Settings(int mode) => new JsonSerializerSettings
        {
            ContractResolver = mode == 2 ? new Route4MeSDK.DataContractResolver() : null
        };

        [DataContract]
        private sealed class OriginalClusterItem
        {
            [DataMember(Name = "cluster", EmitDefaultValue = false)]
            public Cluster Cluster { get; set; }
            [DataMember(Name = "address_count", EmitDefaultValue = false)]
            public double AddressCount { get; set; }
        }

        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes) { }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"clusters\":[" + Flat + "],\"total\":3}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Kind { get; set; }
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }
            public string MediaType { get; private set; }
            public List<HttpResponseMessage> Responses { get; } = new List<HttpResponseMessage>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                Authorization = request.Headers.Authorization?.ToString();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = Kind == 0 ? new StreamContent(new MemoryStream(bytes))
                    : Kind == 1 ? new HttpConnectionResponseContent(bytes) : Kind == 2 ? new StringContent(Body) : new ByteArrayContent(bytes);
                var response = new HttpResponseMessage(Status) { Content = content };
                Responses.Add(response);
                return response;
            }
        }
    }
}