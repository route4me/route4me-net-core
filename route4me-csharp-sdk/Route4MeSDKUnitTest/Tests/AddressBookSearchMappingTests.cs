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

using Newtonsoft.Json;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.DataTypes;
using Route4MeSDK.QueryTypes;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AddressBookSearchMappingTests
    {
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cachedClients;
        private object _cacheLock;
        private object _previousClient;
        private SearchResponseHandler _handler;

        public static IEnumerable<TestCaseData> IdenticalClrCases() => Cases("ExactDuplicate", 3);
        public static IEnumerable<TestCaseData> TrailingColumnCases() => Cases("TrailingDuplicate", 4);
        public static IEnumerable<TestCaseData> AliasCases() => Cases("DistinctAliases", 2);

        private static IEnumerable<TestCaseData> Cases(string name, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode == 1).SetName($"{name}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallInMemoryTransport()
        {
            // Public search methods use a fixed origin. Preserve any previously cached client
            // so this fixture always uses its in-memory transport without affecting other tests.
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cachedClients = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new SearchResponseHandler();
            lock (_cacheLock)
            {
                _previousClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var testClient = _cachedClients[R4MEInfrastructureSettings.MainHost];
                _cachedClients.Remove(R4MEInfrastructureSettings.MainHost);
                if (_previousClient != null)
                    _cachedClients.Add(R4MEInfrastructureSettings.MainHost, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
            }

            _handler.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task MapsApiFieldsInReturnedColumnOrder(bool useAsync)
        {
            var result = await Search(@"{
                ""total"": 1,
                ""fields"": [""schedule_blacklist"", ""address_custom_data"", ""schedule"", ""address_alias"", ""address_id"", ""cached_lat""],
                ""results"": [[[""2026-12-25""], {""tier"":""priority""}, [{""enabled"":true,""mode"":""daily"",""from"":""2026-12-03""}], ""Example contact"", 42, 12.5]]
            }", useAsync);

            Assert.That(result.Item3, Is.Empty);
            Assert.That(result.Item2, Has.Count.EqualTo(1));
            var contact = result.Item2[0];
            Assert.That(contact.ScheduleBlacklist, Is.EqualTo(new[] { "2026-12-25" }));
            Assert.That((Dictionary<string, string>)contact.AddressCustomData,
                Is.EqualTo(new Dictionary<string, string> { { "tier", "priority" } }));
            Assert.That(contact.Schedule, Has.Count.EqualTo(1));
            Assert.That(contact.Schedule[0].Enabled, Is.True);
            Assert.That(contact.Schedule[0].Mode, Is.EqualTo("daily"));
            Assert.That(contact.Schedule[0].From, Is.EqualTo("2026-12-03"));
            Assert.That(contact.AddressAlias, Is.EqualTo("Example contact"));
            Assert.That(contact.AddressId, Is.EqualTo(42));
            Assert.That(contact.CachedLat, Is.EqualTo(12.5));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PreservesClrFieldNamesWithoutReorderingValues(bool useAsync)
        {
            var result = await Search(@"{
                ""total"": 1,
                ""fields"": [""LastName"", ""FirstName"", ""AddressId""],
                ""results"": [[""Lovelace"", ""Ada"", 43]]
            }", useAsync);

            Assert.That(result.Item3, Is.Empty);
            Assert.That(result.Item2[0].LastName, Is.EqualTo("Lovelace"));
            Assert.That(result.Item2[0].FirstName, Is.EqualTo("Ada"));
            Assert.That(result.Item2[0].AddressId, Is.EqualTo(43));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task UnknownFieldsDoNotShiftKnownColumns(bool useAsync)
        {
            var result = await Search(@"{
                ""total"": 1,
                ""fields"": [""address_alias"", ""future_field"", ""visited_count""],
                ""results"": [[""Example contact"", {""nested"":true}, 7]]
            }", useAsync);

            Assert.That(result.Item3, Is.EqualTo("Some of the properties have the wrong name"));
            Assert.That(result.Item2[0].AddressAlias, Is.EqualTo("Example contact"));
            Assert.That(result.Item2[0].VisitedCount, Is.EqualTo(7));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task NullComplexFieldsRemainNull(bool useAsync)
        {
            var result = await Search(@"{
                ""total"": 1,
                ""fields"": [""schedule"", ""address_custom_data"", ""schedule_blacklist""],
                ""results"": [[null, null, null]]
            }", useAsync);

            Assert.That(result.Item3, Is.Empty);
            Assert.That(result.Item2[0].Schedule, Is.Null);
            Assert.That(result.Item2[0].AddressCustomData, Is.Null);
            Assert.That(result.Item2[0].ScheduleBlacklist, Is.Null);
        }

        [TestCaseSource(nameof(IdenticalClrCases))]
        public async Task IdenticalClrColumnsKeepFirstValueAndWarning(int scenario, bool useAsync)
        {
            var first = new[] { "first value", null, "" }[scenario];
            var fields = new[] { "FirstName", "FirstName" };
            var result = await Search(Columns(fields, new object[] { first, "later value" }), useAsync);

            Assert.That(result.Item2, Has.Count.EqualTo(1));
            Assert.That(result.Item2[0].FirstName, Is.EqualTo(first));
            Assert.That(result.Item3, Is.EqualTo("Some of the properties have the wrong name"));
            Assert.That(result.Item1.Fields, Is.EqualTo(fields));
        }

        [TestCaseSource(nameof(TrailingColumnCases))]
        public async Task DuplicateClrColumnsDoNotShiftDistinctWireValues(int scenario, bool useAsync)
        {
            string[] fields;
            object[] values;
            if (scenario == 0)
            {
                fields = new[] { "FirstName", "FirstName", "LastName" };
                values = new object[] { "first value", "ignored duplicate", "last value" };
            }
            else if (scenario == 1)
            {
                fields = new[] { "FirstName", "FirstName", "AddressId" };
                values = new object[] { "first value", "ignored duplicate", 42 };
            }
            else if (scenario == 2)
            {
                fields = new[] { "FirstName", "FirstName", "future_field", "LastName" };
                values = new object[] { "first value", "ignored duplicate", new { nested = true }, "last value" };
            }
            else
            {
                fields = new[] { "FirstName", "LastName", "FirstName" };
                values = new object[] { "first value", "last value", "ignored duplicate" };
            }
            var result = await Search(Columns(fields, values), useAsync);

            Assert.That(result.Item2, Has.Count.EqualTo(1));
            Assert.That(result.Item2[0].FirstName, Is.EqualTo("first value"));
            if (scenario == 1) Assert.That(result.Item2[0].AddressId, Is.EqualTo(42));
            else Assert.That(result.Item2[0].LastName, Is.EqualTo("last value"));
            Assert.That(result.Item3, Is.EqualTo("Some of the properties have the wrong name"));
            Assert.That(result.Item1.Fields, Is.EqualTo(fields));
        }

        [TestCaseSource(nameof(AliasCases))]
        public async Task DifferentApiAndClrSpellingsRemainDistinctColumns(int scenario, bool useAsync)
        {
            var fields = scenario == 0
                ? new[] { "first_name", "FirstName", "LastName" }
                : new[] { "FirstName", "first_name", "LastName" };
            var result = await Search(Columns(fields, new object[] { "earlier alias", "later alias", "last value" }), useAsync);

            Assert.That(result.Item2[0].FirstName, Is.EqualTo("later alias"));
            Assert.That(result.Item2[0].LastName, Is.EqualTo("last value"));
            Assert.That(result.Item3, Is.Empty);
            Assert.That(result.Item1.Fields, Is.EqualTo(fields));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task IdenticalApiColumnsKeepFirstValueAndFollowingColumn(bool useAsync)
        {
            var fields = new[] { "first_name", "first_name", "last_name" };
            var result = await Search(Columns(fields, new object[] { "first value", "ignored duplicate", "last value" }), useAsync);

            Assert.That(result.Item2[0].FirstName, Is.EqualTo("first value"));
            Assert.That(result.Item2[0].LastName, Is.EqualTo("last value"));
            Assert.That(result.Item3, Is.EqualTo("Some of the properties have the wrong name"));
            Assert.That(result.Item1.Fields, Is.EqualTo(fields));
        }

        private static string Columns(string[] fields, object[] values)
        {
            return JsonConvert.SerializeObject(new { total = 1, fields, results = new[] { values } });
        }

        private async Task<Tuple<SearchAddressBookLocationResponse, List<AddressBookContact>, string>> Search(
            string payload, bool useAsync)
        {
            _handler.Payload = payload;
            var manager = new Route4MeManager("");
            var parameters = new AddressBookParameters { Fields = "address_id" };
            Tuple<SearchAddressBookLocationResponse, List<AddressBookContact>, string> result;
            if (useAsync)
            {
                result = await manager.SearchAddressBookLocationAsync(parameters);
            }
            else
            {
                var response = manager.SearchAddressBookLocation(parameters, out var contacts, out var error);
                result = Tuple.Create(response, contacts, error);
            }

            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Total, Is.EqualTo(1));
            return result;
        }

        private sealed class SearchResponseHandler : HttpMessageHandler
        {
            public string Payload { get; set; }
            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
                Assert.That(request.RequestUri.AbsolutePath, Is.EqualTo("/api.v4/address_book.php"));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(Payload)))
                });
            }
        }
    }
}