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
using Route4MeSDK.DataTypes;
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteRenameTests
    {
        private const string Origin = "https://api.route4me.com";
        private const string RouteId = "route /?&+#雪";
        private const string RouteName = "  A & B + /? 雪  ";
        private const string Key = "fixture-rename-key";
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private Func<HttpMessageHandler> _previousFactory;
        private RenameHandler _handler;
        private string _previousKey;
        private TextWriter _previousOutput;
        private StringWriter _output;

        public static IEnumerable<TestCaseData> ResponseCases() => Cases("Response", 6);
        public static IEnumerable<TestCaseData> UnreadableCases() => Cases("Unreadable", 2);
        public static IEnumerable<TestCaseData> HttpCases() => Cases("Http", 1);
        public static IEnumerable<TestCaseData> InputCases() => Cases("Input", 4);
        public static IEnumerable<TestCaseData> ExampleCases() => Cases("Example", 5);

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
            _handler = new RenameHandler();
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

        [TestCase(0)]
        [TestCase(1)]
        public async Task PublicMethodsEncodeTheExactFormAndQuery(int mode)
        {
            var result = await Request(mode);
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1.Success, Is.True);
            Assert.That(result.Item1.Status, Is.Null);
        }

        [TestCaseSource(nameof(ResponseCases))]
        public async Task BothPublishedFlagsRemainIndependentAndNullable(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                "{\"success\":true}", "{\"status\":true}", "{}", "{\"success\":true,\"status\":false}",
                "{\"success\":false,\"error\":\"synthetic rejection\"}", "{\"success\":null,\"status\":null,\"error\":null}"
            }[scenario];
            var result = await Request(mode);
            Assert.That(result.Item2, Is.Empty);
            Assert.That(result.Item1, Is.Not.Null);
            Assert.That(result.Item1.Success, Is.EqualTo(new bool?[] { true, null, null, true, false, null }[scenario]));
            Assert.That(result.Item1.Status, Is.EqualTo(new bool?[] { null, true, null, false, null, null }[scenario]));
            Assert.That(result.Item1.Error, Is.EqualTo(scenario == 4 ? "synthetic rejection" : null));
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(UnreadableCases))]
        public async Task NullAndUnreadableResponsesKeepTheTransportConvention(int scenario, int mode)
        {
            _handler.Body = new[] { "null", "{" }[scenario];
            var result = await Request(mode);
            Assert.That(result.Item1, Is.Null);
            if (scenario == 0) Assert.That(result.Item2, Is.Empty);
            else Assert.That(result.Item2, Is.Not.Empty);
        }

        [TestCaseSource(nameof(HttpCases))]
        public async Task HttpErrorsDoNotAcceptSuccessShapedBodies(int scenario, int mode)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            var result = await Request(mode);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2, Is.Not.Empty);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCaseSource(nameof(InputCases))]
        public void MissingRequiredFieldsFailBeforeTransport(int scenario, int mode)
        {
            var id = scenario == 0 ? null : scenario == 1 ? "" : RouteId;
            var name = scenario == 2 ? null : scenario == 3 ? "" : RouteName;
            var manager = new Route4MeManager(Key);
            if (mode == 1) Assert.ThrowsAsync<ArgumentException>(async () => await manager.RenameRouteAsync(id, name));
            else Assert.Throws<ArgumentException>(() => manager.RenameRoute(id, name, out _));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCaseSource(nameof(ExampleCases))]
        public async Task CompiledExampleReportsOnlyFlagsConservatively(int scenario, int mode)
        {
            _handler.Body = new[]
            {
                "{\"success\":true}", "{\"status\":true}", "{\"success\":true,\"status\":false}",
                "{}", "{\"success\":true}"
            }[scenario];
            if (scenario == 4) _handler.Status = HttpStatusCode.BadRequest;
            Assert.That(await RenameRouteExample.RunAsync(Arguments(mode)), Is.EqualTo(scenario < 2 ? 0 : 1));
            var expected = new[]
            {
                "API rename flags: success=true, status=not returned.", "API rename flags: success=not returned, status=true.",
                "API rename flags: success=true, status=false.",
                "API rename flags: success=not returned, status=not returned.", "Rename response unavailable."
            }[scenario];
            Assert.That(_output.ToString().Trim(), Is.EqualTo(expected));
            AssertWireAndOwnership();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task InvalidCommandMakesNoRequest(int scenario)
        {
            var args = new[]
            {
                null, new[] { "rename-route", RouteId, RouteName },
                new[] { "rename-route", "--async", RouteName, "--rename" },
                new[] { "rename-route", RouteId, RouteName, "--rename", "--unknown" }
            }[scenario];
            Assert.That(await RenameRouteExample.RunAsync(args), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task MissingKeyMakesNoRequest(int mode)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await RenameRouteExample.RunAsync(Arguments(mode)), Is.EqualTo(2));
            Assert.That(_handler.Count, Is.Zero);
        }

        [Test]
        public async Task HelpNeedsNoKeyOrRequest()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await RenameRouteExample.RunAsync(new[] { "rename-route", "--help" }), Is.Zero);
            Assert.That(_handler.Count, Is.Zero);
        }

        private static string[] Arguments(int mode) => mode == 1
            ? new[] { "rename-route", RouteId, RouteName, "--rename", "--async" }
            : new[] { "rename-route", RouteId, RouteName, "--rename" };

        private async Task<Tuple<RouteRenameResponse, string>> Request(int mode)
        {
            var manager = new Route4MeManager(Key);
            var result = mode == 1 ? await manager.RenameRouteAsync(RouteId, RouteName)
                : Tuple.Create(manager.RenameRoute(RouteId, RouteName, out var error), error);
            AssertWireAndOwnership();
            return result;
        }

        private void AssertWireAndOwnership()
        {
            Assert.That(_handler.Count, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/actions/route/rename_route.php"));
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query.AllKeys.Where(key => key != null), Is.EquivalentTo(new[] { "api_key", "format" }));
            Assert.That(query["api_key"], Is.EqualTo(Key));
            Assert.That(query["format"], Is.EqualTo("json"));
            Assert.That(_handler.MediaType, Is.EqualTo("application/x-www-form-urlencoded"));
            var form = HttpUtility.ParseQueryString(_handler.RequestBody);
            Assert.That(form.AllKeys, Is.EquivalentTo(new[] { "route_id", "route_name" }));
            Assert.That(form["route_id"], Is.EqualTo(RouteId));
            Assert.That(form["route_name"], Is.EqualTo(RouteName));
            Assert.That(_handler.HasAuthorization, Is.False);
            Assert.Throws<ObjectDisposedException>(() => _handler.RequestContent.ReadAsStringAsync().GetAwaiter().GetResult());
            foreach (var response in _handler.Responses) Assert.That(response.DisposeCalls, Is.EqualTo(1));
        }

        private sealed class ObservedResponse : HttpResponseMessage
        {
            public ObservedResponse(HttpStatusCode status) : base(status) { }
            public int DisposeCalls { get; private set; }
            protected override void Dispose(bool disposing) { if (disposing) DisposeCalls++; base.Dispose(disposing); }
        }

        private sealed class RenameHandler : HttpMessageHandler
        {
            public string Body { get; set; } = "{\"success\":true}";
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int Count { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string MediaType { get; private set; }
            public string RequestBody { get; private set; }
            public HttpContent RequestContent { get; private set; }
            public bool HasAuthorization { get; private set; }
            public List<ObservedResponse> Responses { get; } = new List<ObservedResponse>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Uri = request.RequestUri;
                Method = request.Method;
                RequestContent = request.Content;
                MediaType = request.Content.Headers.ContentType.MediaType;
                RequestBody = await request.Content.ReadAsStringAsync();
                HasAuthorization = request.Headers.Authorization != null || request.Headers.Contains("x-api-key");
                var bytes = Encoding.UTF8.GetBytes(Body);
                HttpContent content = new StreamContent(new MemoryStream(bytes));
                var response = new ObservedResponse(Status) { Content = content };
                Responses.Add(response);
                return response;
            }
        }
    }
}