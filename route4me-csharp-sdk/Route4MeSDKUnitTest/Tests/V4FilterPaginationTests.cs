using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class V4FilterPaginationTests
    {
        private const string Origin = "https://api.route4me.com";
        private Func<HttpMessageHandler> _savedFactory;
        private CultureInfo _savedCulture;
        private IDictionary _cache;
        private object _cacheLock;
        private object _savedClient;
        private CaptureHandler _handler;
        private Route4MeManager _manager;

        [SetUp]
        public void InstallTransport()
        {
            _savedFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _savedCulture = CultureInfo.CurrentCulture;
            _handler = new CaptureHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            _manager = new Route4MeManager("");
            var type = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)type.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = type.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            lock (_cacheLock)
            {
                _savedClient = _cache[Origin];
                _cache.Remove(Origin);
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            try
            {
                lock (_cacheLock)
                {
                    var client = _cache[Origin];
                    _cache.Remove(Origin);
                    if (_savedClient != null) _cache[Origin] = _savedClient;
                    if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
                }
                foreach (var response in _handler.Responses) response.Dispose();
                _handler.Dispose();
            }
            finally
            {
                Route4MeConfig.HttpMessageHandlerFactory = _savedFactory;
                CultureInfo.CurrentCulture = _savedCulture;
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        [TestCase(16)]
        [TestCase(17)]
        [TestCase(18)]
        [TestCase(19)]
        [TestCase(20)]
        [TestCase(21)]
        [TestCase(22)]
        [TestCase(23)]
        [TestCase(24)]
        [TestCase(25)]
        [TestCase(26)]
        [TestCase(27)]
        [TestCase(28)]
        [TestCase(29)]
        [TestCase(30)]
        [TestCase(31)]
        public async Task FilterSearchAddsOnlyUnambiguousPositiveBodyPagination(int scenario)
        {
            var useAsync = scenario % 2 != 0;
            var kind = scenario / 2;
            var input = CreateInput(kind);
            if (kind == 5) CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var original = R4MeUtils.SerializeObjectToJson(input);
            var fields = input.Fields;
            var filter = input.Filter;
            var collection = input.ParametersCollection;
            var collectionState = CollectionState(collection);
            var expectedQuery = QueryFor(input, useAsync);
            var offset = input.Offset;
            var limit = input.Limit;
            var result = await Search(input, useAsync);

            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1.Total, Is.EqualTo(1));
            Assert.That(result.Item1.Results.Single().AddressId, Is.EqualTo(19));
            Assert.That(result.Item1.Results.Single().FirstName, Is.EqualTo("synthetic"));
            Assert.That(_handler.Calls, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(R4MEInfrastructureSettings.AddressBook));
            Assert.That(_handler.Uri.Query, Is.EqualTo(expectedQuery));
            Assert.That(_handler.MediaType, Is.EqualTo("application/json"));
            Assert.That(_handler.Charset, Is.Null);
            var body = ReadJson(_handler.Body);
            var previousBody = ReadJson(original);
            Assert.That(JToken.DeepEquals(body["fields"], previousBody["fields"]), Is.True);
            Assert.That(JToken.DeepEquals(body["filter"], previousBody["filter"]), Is.True);

            // These scenario expectations are independent of the production member/key-selection implementation.
            var includeOffset = new[] { 0, 1, 5, 7, 9, 11, 12, 13, 14, 15 }.Contains(kind);
            var includeLimit = new[] { 0, 2, 5, 6, 8, 11, 12, 13, 14, 15 }.Contains(kind);
            AssertPagination(body, "offset", offset, includeOffset);
            AssertPagination(body, "limit", limit, includeLimit);
            Assert.That(body.Properties().Count(), Is.EqualTo(2 + (includeOffset ? 1 : 0) + (includeLimit ? 1 : 0)));
            if (!includeOffset && !includeLimit) Assert.That(_handler.Body, Is.EqualTo(original));
            Assert.That(input.Offset, Is.EqualTo(offset));
            Assert.That(input.Limit, Is.EqualTo(limit));
            Assert.That(input.Fields, Is.SameAs(fields));
            Assert.That(input.Filter, Is.SameAs(filter));
            if (collection != null)
            {
                Assert.That(input.ParametersCollection, Is.SameAs(collection));
                Assert.That(CollectionState(collection), Is.EqualTo(collectionState));
            }
            else Assert.That(input.ParametersCollection, Is.Not.Null.And.Empty);
            Assert.That(input.ConvertBooleansToInteger, Is.True, "The existing PrepareForSerialization behavior is retained.");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public async Task OtherOperationsUsingTheSameModelStayUnchanged(int scenario)
        {
            var input = CreateInput(0);
            var useAsync = scenario % 2 != 0;
            var operation = scenario / 2;
            var originalBody = R4MeUtils.SerializeObjectToJson(input);
            string error;
            object result;
            if (operation == 0)
            {
                _handler.ResponseBody = "[]";
                if (useAsync) { var tuple = await _manager.GetAddressBookGroupsAsync(input); result = tuple.Item1; error = tuple.Item2; }
                else result = _manager.GetAddressBookGroups(input, out error);
            }
            else if (operation == 1)
            {
                _handler.ResponseBody = "{\"group_id\":\"synthetic-group\"}";
                if (useAsync) { var tuple = await _manager.GetAddressBookGroupAsync(input); result = tuple.Item1; error = tuple.Item2; }
                else result = _manager.GetAddressBookGroup(input, out error);
            }
            else if (operation == 2)
            {
                _handler.ResponseBody = "{\"results\":[],\"fields\":[],\"total\":0}";
                if (useAsync) { var tuple = await _manager.GetAddressBookContactsByGroupAsync(input); result = tuple.Item1; error = tuple.Item2; }
                else result = _manager.GetAddressBookContactsByGroup(input, out error);
            }
            else
            {
                _handler.ResponseBody = "{\"status\":true}";
                if (useAsync) { var tuple = await _manager.RemoveAddressBookGroupAsync(input); result = tuple.Item1; error = tuple.Item2; }
                else result = _manager.RemoveAddressBookGroup(input, out error);
            }
            Assert.That(error, Is.Empty);
            Assert.That(result, Is.Not.Null);
            Assert.That(_handler.Calls, Is.EqualTo(1));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo(operation == 2 ? R4MEInfrastructureSettings.AddressBookGroupSearch : R4MEInfrastructureSettings.AddressBookGroup));
            Assert.That(_handler.Method, Is.EqualTo(operation < 2 ? HttpMethod.Get : operation == 2 ? HttpMethod.Post : HttpMethod.Delete));
            if (operation < 3) Assert.That(_handler.Uri.Query, Is.EqualTo(QueryFor(input, useAsync)));
            if (operation < 2) Assert.That(_handler.Body, Is.Null);
            else if (operation == 2) Assert.That(_handler.Body, Is.EqualTo(originalBody));
            else Assert.That(ReadJson(_handler.Body).Properties().Select(property => property.Name), Is.EqualTo(new[] { "group_id" }));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task SearchKeepsResponseAndErrorParsing(int scenario)
        {
            var kind = scenario / 2;
            _handler.Status = kind == 0 ? HttpStatusCode.BadRequest : HttpStatusCode.OK;
            _handler.ResponseBody = kind == 0 ? "{\"errors\":[\"synthetic failure\"]}" : kind == 1 ? "{" : "null";
            var result = await Search(CreateInput(0), scenario % 2 != 0);
            Assert.That(result.Item1, Is.Null);
            if (kind == 0) Assert.That(result.Item2, Is.EqualTo("synthetic failure"));
            else if (kind == 1) Assert.That(result.Item2, Is.Not.Null.And.Not.Empty);
            else Assert.That(result.Item2, Is.Empty);
            Assert.That(_handler.Calls, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void NullInputKeepsItsSynchronousFailure(int scenario)
        {
            if (scenario == 0) Assert.Throws<NullReferenceException>(() => _manager.SearchAddressBookContactsByFilter(null, out _));
            else Assert.Throws<NullReferenceException>(() => { _manager.SearchAddressBookContactsByFilterAsync(null); });
            Assert.That(_handler.Calls, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void PublicSerializationMetadataAndStandaloneJsonStayUnchanged(int scenario)
        {
            var input = CreateInput(0);
            var json = scenario == 0 ? R4MeUtils.SerializeObjectToJson(input)
                : scenario == 1 ? R4MeUtils.SerializeObjectToJson(input, false) : JsonConvert.SerializeObject(input);
            Assert.That(ReadJson(json).Properties().Select(property => property.Name).OrderBy(name => name), Is.EqualTo(new[] { "fields", "filter" }));
            foreach (var name in new[] { "Offset", "Limit" })
            {
                var property = typeof(AddressBookGroupParameters).GetProperty(name);
                Assert.That(property.GetCustomAttribute<DataMemberAttribute>(), Is.Null);
                var attribute = property.GetCustomAttribute<HttpQueryMemberAttribute>();
                Assert.That(attribute.Name, Is.EqualTo(name.ToLowerInvariant()));
                Assert.That(attribute.EmitDefaultValue, Is.False);
                Assert.That(attribute.DefaultValue, Is.Null);
            }
        }

        private static AddressBookGroupParameters CreateInput(int kind)
        {
            var input = new AddressBookGroupParameters
            {
                Fields = new[] { "address_id", "first_name" },
                Filter = new AddressBookGroupFilterParameter { Query = "synthetic", Display = "all" },
                GroupId = "synthetic-group",
                Offset = 12,
                Limit = 25
            };
            switch (kind)
            {
                case 1: input.Limit = 0; break;
                case 2: input.Offset = 0; break;
                case 3: input.Offset = 0; input.Limit = 0; break;
                case 4: input.Offset = -1; input.Limit = -2; break;
                case 5: input.Offset = int.MaxValue; input.Limit = int.MaxValue; break;
                case 6: input.ParametersCollection.Add("offset", "99"); break;
                case 7: input.ParametersCollection.Add("limit", "99"); break;
                case 8: input.ParametersCollection.Add("OFFSET", null); break;
                case 9: input.ParametersCollection.Add("LiMiT", "7"); input.ParametersCollection.Add("LiMiT", "8"); break;
                case 10: input.ParametersCollection.Add("OFFSET", "0"); input.ParametersCollection.Add("limit", ""); break;
                case 11: input.ParametersCollection.Add("custom", "one"); input.ParametersCollection.Add("custom", "two"); break;
                case 12: input.ParametersCollection = null; break;
                case 13: input.Fields = null; input.Filter = null; break;
                case 14: input.Fields = new[] { "quoted\"field", "東京" }; input.Filter.Query = "2026-03-04T12:30:40.1234567+05:30"; break;
                case 15: input.ParametersCollection.Add(null, "opaque"); break;
            }
            return input;
        }

        private async Task<Tuple<AddressBookContactsResponse, string>> Search(AddressBookGroupParameters input, bool useAsync)
        {
            if (useAsync) return await _manager.SearchAddressBookContactsByFilterAsync(input);
            var result = _manager.SearchAddressBookContactsByFilter(input, out var error);
            return Tuple.Create(result, error);
        }

        private static string QueryFor(AddressBookGroupParameters input, bool useAsync)
        {
            var copy = new AddressBookGroupParameters { GroupId = input.GroupId, Offset = input.Offset, Limit = input.Limit };
            if (input.ParametersCollection != null) copy.ParametersCollection.Add(input.ParametersCollection);
            copy.PrepareForSerialization();
            var query = copy.Serialize("");
            if (!useAsync) query = query.Replace("?&", "?");
            return new Uri(Origin + "/fixture" + query).Query;
        }

        private static string[] CollectionState(NameValueCollection collection) => collection?.AllKeys
            .Select(key => (key ?? "<null>") + ":" + string.Join("|", collection.GetValues(key) ?? new[] { "<null>" })).ToArray();

        private static JObject ReadJson(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                return JObject.Load(reader);
        }

        private static void AssertPagination(JObject body, string name, int value, bool included)
        {
            if (!included) Assert.That(body.Property(name), Is.Null, "Existing omission/custom-query semantics for " + name);
            else
            {
                Assert.That(body[name], Is.Not.Null, "Missing documented body member " + name);
                Assert.That(body[name].Type, Is.EqualTo(JTokenType.Integer));
                Assert.That((int)body[name], Is.EqualTo(value));
            }
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public int Calls { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string Body { get; private set; }
            public string MediaType { get; private set; }
            public string Charset { get; private set; }
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{\"results\":[{\"address_id\":19,\"first_name\":\"synthetic\"}],\"total\":1,\"fields\":[\"address_id\",\"first_name\"]}";
            public List<HttpResponseMessage> Responses { get; } = new List<HttpResponseMessage>();
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Calls++;
                Method = request.Method;
                Uri = request.RequestUri;
                Assert.That(Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
                Assert.That(Uri.Query, Does.Not.Contain("api_key"));
                Body = request.Content == null ? null : await request.Content.ReadAsStringAsync();
                MediaType = request.Content?.Headers.ContentType?.MediaType;
                Charset = request.Content?.Headers.ContentType?.CharSet;
                var response = new HttpResponseMessage(Status)
                {
                    RequestMessage = request,
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(ResponseBody)))
                };
                Responses.Add(response);
                return response;
            }
        }
    }
}
