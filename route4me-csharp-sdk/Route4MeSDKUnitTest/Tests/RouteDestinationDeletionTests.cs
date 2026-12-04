using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using Route4MeSDK.Examples;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RouteDestinationDeletionTests
    {
        private const string Origin = "https://wh.route4me.com";
        private const string DestinationJson = "{\"route_destination_id\":4294967297,\"route_id\":\"synthetic-route\",\"dst_lat\":0,\"dst_lng\":-3.5,\"is_visited\":false,\"is_depot\":true,\"EXT_FIELD_custom_data\":\"2030-01-02T03:04:05.1234567+03:00\",\"future\":{\"items\":[0,false,null,\"2030-01-02T00:00:00Z\"]}}";
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _clients;
        private object _cacheLock;
        private object _previousClient;
        private DeletionHandler _handler;
        private CultureInfo _previousCulture;
        private string _previousKey;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;
        private StringWriter _error;

        [SetUp]
        public void InstallTransport()
        {
            var holder = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _clients = (IDictionary)holder.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holder.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _handler = new DeletionHandler();
            lock (_cacheLock)
            {
                _previousClient = _clients[Origin];
                _clients.Remove(Origin);
                _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
                Route4MeConfig.HttpMessageHandlerFactory = () => _handler;
            }
            _previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-EG");
            _previousKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "fixture");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter(CultureInfo.InvariantCulture);
            _error = new StringWriter(CultureInfo.InvariantCulture);
            Console.SetOut(_output);
            Console.SetError(_error);
        }

        [TearDown]
        public void RestoreTransport()
        {
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
            _error.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousKey);
            CultureInfo.CurrentCulture = _previousCulture;
            lock (_cacheLock)
            {
                var testClient = _clients[Origin];
                _clients.Remove(Origin);
                if (_previousClient != null) _clients.Add(Origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
        }

        public static IEnumerable<TestCaseData> ContractCases()
        {
            for (var caller = 0; caller < 4; caller++)
                for (var content = 0; content < 3; content++)
                    yield return new TestCaseData(caller, content).SetName($"DeleteContract_C{caller}_H{content}");
        }

        [TestCaseSource(nameof(ContractCases))]
        public async Task PreservesContract(int caller, int content)
        {
            _handler.ContentKind = content;
            var result = await Invoke(caller, 4294967297L);
            Assert.That(result.Item2, Is.Null);
            Assert.That(result.Item1["route_destination_id"].Value<long>(), Is.EqualTo(4294967297L));
            Assert.That(result.Item1["route_id"].Value<string>(), Is.EqualTo("synthetic-route"));
            Assert.That(result.Item1["dst_lat"].Value<double>(), Is.Zero);
            Assert.That(result.Item1["dst_lng"].Value<double>(), Is.EqualTo(-3.5));
            Assert.That(result.Item1["is_visited"].Value<bool>(), Is.False);
            Assert.That(result.Item1["is_depot"].Value<bool>(), Is.True);
            Assert.That(result.Item1["EXT_FIELD_custom_data"].Type, Is.EqualTo(JTokenType.String));
            Assert.That(result.Item1["EXT_FIELD_custom_data"].Value<string>(), Is.EqualTo("2030-01-02T03:04:05.1234567+03:00"));
            Assert.That(result.Item1["future"]["items"][2].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(result.Item1["future"]["items"][3].Type, Is.EqualTo(JTokenType.String));
            Assert.That(result.Item1["future"]["items"][3].Value<string>(), Is.EqualTo("2030-01-02T00:00:00Z"));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/api/v5.0/route-destinations/4294967297"));
            Assert.That(_handler.Uri.Query, Does.Not.Contain("api_key"));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer fixture"));
            Assert.That(_handler.Body, Is.Empty);
            Assert.That(_handler.ContentType, Is.Null);
            Assert.ThrowsAsync<ObjectDisposedException>(async () => { await _handler.RequestContent.ReadAsByteArrayAsync(); });
        }

        public static IEnumerable<TestCaseData> StateCases()
        {
            for (var caller = 0; caller < 2; caller++)
                for (var state = 0; state < 4; state++)
                    yield return new TestCaseData(caller, state).SetName($"DeleteState_A{caller}_S{state}");
        }

        [TestCaseSource(nameof(StateCases))]
        public async Task PreservesFieldsAndRejectsNullRoot(int caller, int state)
        {
            var responses = new[] { "{}", "null", "{\"dst_lat\":null,\"is_visited\":null}", "{\"dst_lat\":0,\"is_visited\":false,\"status\":false}" };
            _handler.Response = responses[state];
            var result = await Invoke(caller, long.MaxValue);
            Assert.That(_handler.Uri.AbsolutePath, Does.EndWith("/9223372036854775807"));
            if (state == 1)
            {
                Assert.That(result.Item1, Is.Null);
                Assert.That(result.Item2.Status, Is.False);
                Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
                return;
            }
            Assert.That(result.Item2, Is.Null);
            if (state == 0) Assert.That(result.Item1.Count, Is.Zero);
            if (state == 2)
            {
                Assert.That(result.Item1["dst_lat"].Type, Is.EqualTo(JTokenType.Null));
                Assert.That(result.Item1["is_visited"].Type, Is.EqualTo(JTokenType.Null));
            }
            if (state == 3)
            {
                Assert.That(result.Item1["dst_lat"].Value<int>(), Is.Zero);
                Assert.That(result.Item1["is_visited"].Value<bool>(), Is.False);
                Assert.That(result.Item1["status"].Value<bool>(), Is.False);
            }
        }

        public static IEnumerable<TestCaseData> HttpErrorCases()
        {
            for (var caller = 0; caller < 2; caller++)
                for (var content = 0; content < 3; content++)
                    foreach (var status in new[] { 400, 406 })
                        yield return new TestCaseData(caller, content, status).SetName($"DeleteHttpError_A{caller}_H{content}_S{status}");
        }

        [TestCaseSource(nameof(HttpErrorCases))]
        public async Task HttpErrorsCannotBecomeSuccess(int caller, int content, int status)
        {
            _handler.ContentKind = content;
            _handler.Status = (HttpStatusCode)status;
            var result = await Invoke(caller, 1);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages, Is.Not.Empty);
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.ThrowsAsync<ObjectDisposedException>(async () => { await _handler.RequestContent.ReadAsByteArrayAsync(); });
        }

        public static IEnumerable<TestCaseData> MalformedCases()
        {
            var responses = new[] { "", "[]", "true", "\"value\"", "{} {}", "{bad" };
            for (var caller = 0; caller < 2; caller++)
                for (var value = 0; value < responses.Length; value++)
                    yield return new TestCaseData(caller, responses[value]).SetName($"DeleteMalformed_A{caller}_P{value}");
        }

        [TestCaseSource(nameof(MalformedCases))]
        public async Task ResponseReadingFailuresUseResultResponse(int caller, string response)
        {
            _handler.Response = response;
            var result = await Invoke(caller, 1);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(result.Item2.Messages.ContainsKey("Error"), Is.True);
            Assert.That(_handler.Requests, Is.EqualTo(1));
        }

        public static IEnumerable<TestCaseData> InvalidIdCases()
        {
            var ids = new[] { 0L, -1L, long.MinValue };
            for (var caller = 0; caller < 4; caller++)
                for (var index = 0; index < ids.Length; index++)
                    yield return new TestCaseData(caller, ids[index]).SetName($"DeleteInvalidId_C{caller}_I{index}");
        }

        [TestCaseSource(nameof(InvalidIdCases))]
        public async Task InvalidIdsDoNotSendRequests(int caller, long id)
        {
            var result = await Invoke(caller, id);
            Assert.That(result.Item1, Is.Null);
            Assert.That(result.Item2.Status, Is.False);
            Assert.That(_handler.Requests, Is.Zero);
        }

        public static IEnumerable<TestCaseData> InvalidExampleCases()
        {
            var values = new[]
            {
                null, new string[0], new[] { "1" }, new[] { "1", "--delete", "extra" },
                new[] { "0", "--delete" }, new[] { "-1", "--delete" }, new[] { "abc", "--delete" },
                new[] { "1", "--help" }, new[] { "9223372036854775808", "--delete" }, new[] { "1e3", "--delete" }
            };
            for (var index = 0; index < values.Length; index++)
                yield return new TestCaseData(new object[] { values[index] }).SetName($"DeleteExampleInvalid_{index}");
        }

        [TestCaseSource(nameof(InvalidExampleCases))]
        public async Task ExampleRequiresExplicitIdAndOptIn(string[] args)
        {
            Assert.That(await RouteDestinationDeletionExample.RunAsync(args), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0, TestName = "DeleteExampleResult_0")]
        [TestCase(1, TestName = "DeleteExampleResult_1")]
        [TestCase(2, TestName = "DeleteExampleResult_2")]
        public async Task ExampleReportsOnlyFixedOutcome(int scenario)
        {
            if (scenario == 1) _handler.Status = HttpStatusCode.BadRequest;
            if (scenario == 2) _handler.Response = "null";
            Assert.That(await RouteDestinationDeletionExample.RunAsync(new[] { "1", "--delete" }), Is.EqualTo(scenario == 0 ? 0 : 1));
            Assert.That(_handler.Requests, Is.EqualTo(1));
            Assert.That(_handler.Uri.AbsolutePath, Does.EndWith("/1"));
            Assert.That(_output.ToString(), Is.EqualTo(scenario == 0 ? "Destination deletion response received." + Environment.NewLine : string.Empty));
            Assert.That(_error.ToString(), Is.EqualTo(scenario == 0 ? string.Empty : "No successful destination deletion response was received." + Environment.NewLine));
        }

        [Test]
        public async Task DeleteExampleMissingKey()
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.That(await RouteDestinationDeletionExample.RunAsync(new[] { "1", "--delete" }), Is.EqualTo(1));
            Assert.That(_handler.Requests, Is.Zero);
            Assert.That(_output.ToString(), Is.Empty);
        }

        private static async Task<Tuple<JObject, ResultResponse>> Invoke(int caller, long id)
        {
            if (caller == 0)
            {
                var response = new RouteDestinationsManagerV5("fixture").DeleteDestination(id, out var error);
                return Tuple.Create(response, error);
            }
            if (caller == 1) return await new RouteDestinationsManagerV5("fixture").DeleteDestinationAsync(id);
            if (caller == 2)
            {
                var response = new Route4MeManagerV5("fixture").DeleteDestination(id, out var error);
                return Tuple.Create(response, error);
            }
            return await new Route4MeManagerV5("fixture").DeleteDestinationAsync(id);
        }

        private sealed class DeletionHandler : HttpMessageHandler
        {
            public string Response { get; set; } = DestinationJson;
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public int ContentKind { get; set; }
            public int Requests { get; private set; }
            public Uri Uri { get; private set; }
            public HttpMethod Method { get; private set; }
            public string Authorization { get; private set; }
            public byte[] Body { get; private set; }
            public string ContentType { get; private set; }
            public HttpContent RequestContent { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                Uri = request.RequestUri;
                Method = request.Method;
                Authorization = request.Headers.Authorization?.ToString();
                RequestContent = request.Content;
                await Task.Delay(1).ConfigureAwait(false);
                Body = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                ContentType = request.Content.Headers.ContentType?.MediaType;
                var bytes = Encoding.UTF8.GetBytes(Response);
                HttpContent content = ContentKind == 0
                    ? (HttpContent)new StreamContent(new MemoryStream(bytes))
                    : ContentKind == 1
                        ? new StringContent(Response, Encoding.UTF8, "application/json")
                        : new HttpConnectionResponseContent(bytes);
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