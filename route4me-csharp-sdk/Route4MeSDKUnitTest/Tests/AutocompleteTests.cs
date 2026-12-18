using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

using NUnit.Framework;

using Route4MeSDK;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class AutocompleteTests
    {
        private const string Origin = "https://api.route4me.com";
        private const string Key = "fixture-autocomplete-key";
        private const string Address = "100 Synthetic Exa";
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private Func<HttpMessageHandler> _previousFactory;
        private AutocompleteHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> RawCases() => Cases("Raw", 3);
        public static IEnumerable<TestCaseData> QueryCases() => Cases("Query", 2);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 2);

        private static IEnumerable<TestCaseData> Cases(string group, int count)
        {
            for (int scenario = 0; scenario < count; scenario++)
                for (int mode = 0; mode < 2; mode++)
                    yield return new TestCaseData(scenario, mode).SetName($"{group}_{scenario}_{mode}");
        }

        [SetUp]
        public void InstallTransport()
        {
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", Key);
            _previousOutput = Console.Out;
            _output = new StringWriter();
            Console.SetOut(_output);
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new AutocompleteHandler();
            lock (_cacheLock)
            {
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                _previousClient = _cache[Origin];
                _cache.Remove(Origin);
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
        }

        [TearDown]
        public void RestoreTransport()
        {
            lock (_cacheLock)
            {
                var client = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
                if (client != null) ((HttpClient)client.GetType().GetProperty("HttpClient").GetValue(client)).Dispose();
            }
            foreach (var response in _handler.Responses) response.Dispose();
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            Console.SetOut(_previousOutput);
            _output.Dispose();
        }

        [TestCaseSource(nameof(RawCases))]
        public async Task SuccessfulTextIsPreservedWithoutInventingAResponseShape(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                " \r\n{\"status\":\"OK\",\"results\":[{\"address\":\"synthetic-only\"}],\"future\":{\"date\":\"2026-12-04T08:30:00+01:00\",\"number\":12345678901234567890.123456789}}\r\n ",
                "{\"status\":\"OK\",\"results\":1}", "No address specified"
            }[scenario];
            var result = await Request(mode, Address);
            Assert.That(result.Item1, Is.EqualTo(_handler.Body));
            Assert.That(result.Item2, Is.Empty);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(QueryCases))]
        public async Task AddressIsOneOpaqueQueryValueAndNullIsOmitted(int scenario, int mode)
        {
            var address = new[] { null, "  + café / %2F?&address=second&api_key=changed#雪  " }[scenario];
            var result = await Request(mode, address);
            Assert.That(result.Item1, Is.EqualTo(_handler.Body));
            Assert.That(result.Item2, Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task HttpFailureRetainsExistingErrorConvention(int mode)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Request(mode, Address);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task ExactExampleDisplaysOnlyASupportedArrayCount(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                "{\"status\":\"OK\",\"results\":[{\"address\":\"synthetic-private-data\"},null]}",
                "{\"status\":\"OK\",\"results\":1}"
            }[scenario];
            Assert.That(await AutocompleteExample.RunAsync(Arguments(mode)), Is.EqualTo(scenario == 0 ? 0 : 1));
            var expected = scenario == 0 ? "Returned autocomplete entries: 2" : "Autocomplete summary unavailable.";
            Assert.That(_output.ToString().Trim(), Is.EqualTo(expected));
            AssertWire(Address);
        }

        [Test]
        public async Task ReservedFlagIsNotSentAsAnAddress()
        {
            Assert.That(await AutocompleteExample.RunAsync(new[] { "autocomplete", "--async" }), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task MissingKeyMakesNoRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await AutocompleteExample.RunAsync(Arguments(1)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(int mode) => mode == 1 ? new[] { "autocomplete", Address, "--async" } : new[] { "autocomplete", Address };

        private async Task<Tuple<string, string>> Request(int mode, string address)
        {
            var manager = new Route4MeManager(Key);
            var result = mode == 1 ? await manager.AutocompleteAddressAsync(address) : Tuple.Create(manager.AutocompleteAddress(address, out var error), error);
            AssertWire(address);
            return result;
        }

        private void AssertWire(string address)
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/autocomplete.php"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.EqualTo(address == null ? new[] { "api_key" } : new[] { "api_key", "address" }));
            Assert.That(query.GetValues("api_key"), Is.EqualTo(new[] { Key }));
            Assert.That(query.GetValues("address"), Is.EqualTo(address == null ? null : new[] { address }));
            Assert.That(_handler.HasBody, Is.False);
            Assert.That(_handler.HasAuthorization, Is.False);
        }

        private sealed class AutocompleteHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"status\":\"OK\",\"results\":[]}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public bool HasBody { get; private set; }
            public bool HasAuthorization { get; private set; }
            public List<HttpResponseMessage> Responses { get; } = new List<HttpResponseMessage>();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                HasBody = request.Content != null;
                HasAuthorization = request.Headers.Authorization != null || request.Headers.Contains("x-api-key");
                var response = new HttpResponseMessage(Status) { Content = new StringContent(Body, Encoding.UTF8, "application/json") };
                Responses.Add(response);
                return Task.FromResult(response);
            }
        }
    }
}