using System;
using System.Collections;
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

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.Examples;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class MemberConfigurationSettingsTests
    {
        private const string Origin = "https://wh.route4me.com";
        private string _previousApiKey;
        private Func<HttpMessageHandler> _previousFactory;
        private IDictionary _cache;
        private object _cacheLock;
        private object _previousClient;
        private CaptureHandler _handler;
        private TextWriter _previousOutput;
        private TextWriter _previousError;
        private StringWriter _output;

        [SetUp]
        public void InstallTransport()
        {
            _previousApiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", "unused");
            _previousOutput = Console.Out;
            _previousError = Console.Error;
            _output = new StringWriter();
            Console.SetOut(_output);
            Console.SetError(_output);
            var holderType = typeof(Route4MeConfig).Assembly.GetType("Route4MeSDKLibrary.HttpClientHolderManager");
            _cache = (IDictionary)holderType.GetField("HttpClientWrappers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _cacheLock = holderType.GetField("SyncRoot", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            _previousFactory = Route4MeConfig.HttpMessageHandlerFactory;
            _handler = new CaptureHandler();
            lock (_cacheLock)
            {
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
                var testClient = _cache[Origin];
                _cache.Remove(Origin);
                if (_previousClient != null) _cache.Add(Origin, _previousClient);
                if (testClient != null)
                    ((HttpClient)testClient.GetType().GetProperty("HttpClient").GetValue(testClient)).Dispose();
                Route4MeConfig.HttpMessageHandlerFactory = _previousFactory;
            }
            _handler.Dispose();
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", _previousApiKey);
            Console.SetOut(_previousOutput);
            Console.SetError(_previousError);
            _output.Dispose();
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(5, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        [TestCase(5, true)]
        public async Task OptionalFiltersUseTheDocumentedQuery(int scenario, bool asynchronous)
        {
            string mcs = scenario == 2 || scenario == 4 ? "fixture +&/\u00e9" : scenario == 5 ? string.Empty : null;
            string key = scenario == 3 || scenario == 4 ? "fixture key?#" : scenario == 5 ? string.Empty : null;
            var parameters = scenario == 0 ? null : new MemberConfigurationSettingsParameters
            {
                Mcs = mcs,
                ConfigKey = key
            };
            var response = await Invoke(asynchronous ? 1 : 0, parameters);
            Assert.That(response.Item2, Is.Null);
            AssertRequest(mcs, key);
            if (parameters != null)
            {
                Assert.That(parameters.Mcs, Is.EqualTo(mcs));
                Assert.That(parameters.ConfigKey, Is.EqualTo(key));
                Assert.That(parameters.ParametersCollection.Count, Is.Zero);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task TypedFieldsPreserveVisibilityAndOptionalValues(int mode)
        {
            _handler.ResponseBody = "{\"result\":\"OK\",\"data\":[{\"member_id\":4294967296,\"config_key\":\"synthetic-key\",\"config_value\":\"synthetic-value\",\"is_hidden_value\":true,\"can_unhide_value\":false},{\"member_id\":0,\"config_key\":\"\",\"config_value\":\"\",\"is_hidden_value\":false,\"can_unhide_value\":true},{},{\"member_id\":null,\"config_value\":null,\"is_hidden_value\":null,\"can_unhide_value\":null}]}";
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Result, Is.EqualTo("OK"));
            Assert.That(response.Item1.Data.Length, Is.EqualTo(4));
            var setting = response.Item1.Data[0];
            Assert.That(setting.MemberId, Is.EqualTo(4294967296L));
            Assert.That(setting.ConfigKey, Is.EqualTo("synthetic-key"));
            Assert.That(setting.ConfigValue, Is.EqualTo("synthetic-value"));
            Assert.That(setting.IsHiddenValue, Is.True);
            Assert.That(setting.CanUnhideValue, Is.False);
            Assert.That(response.Item1.Data[1].MemberId, Is.Zero);
            Assert.That(response.Item1.Data[1].ConfigKey, Is.Empty);
            Assert.That(response.Item1.Data[1].ConfigValue, Is.Empty);
            Assert.That(response.Item1.Data[1].IsHiddenValue, Is.False);
            Assert.That(response.Item1.Data[1].CanUnhideValue, Is.True);
            foreach (var item in response.Item1.Data.Skip(2))
            {
                Assert.That(item.MemberId, Is.Null);
                Assert.That(item.ConfigValue, Is.Null);
                Assert.That(item.IsHiddenValue, Is.Null);
                Assert.That(item.CanUnhideValue, Is.Null);
            }
            AssertRequest(null, null);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(3, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 1)]
        [TestCase(0, 2)]
        [TestCase(1, 2)]
        [TestCase(2, 2)]
        [TestCase(3, 2)]
        [TestCase(0, 3)]
        [TestCase(1, 3)]
        [TestCase(2, 3)]
        [TestCase(3, 3)]
        public async Task DataStatesRemainDistinct(int mode, int shape)
        {
            _handler.ResponseBody = new[] { "{\"result\":\"OK\",\"data\":[]}", "{}", "{\"result\":\"OK\",\"data\":null}", "null" }[shape];
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            if (shape == 3) Assert.That(response.Item1, Is.Null);
            else
            {
                Assert.That(response.Item1.Result, Is.EqualTo(shape == 1 ? null : "OK"));
                if (shape == 0) Assert.That(response.Item1.Data, Is.Empty);
                else Assert.That(response.Item1.Data, Is.Null);
            }
            AssertRequest(null, null);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public async Task HttpFailuresRetainTheSdkError(int mode, bool connectionContent)
        {
            _handler.Status = HttpStatusCode.BadRequest;
            _handler.ConnectionContent = connectionContent;
            _handler.ResponseBody = "{\"result\":\"OK\",\"data\":[]}";
            var response = await Invoke(mode);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest(null, null);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public async Task MalformedContentRetainsTheSdkError(int mode, bool empty)
        {
            _handler.ResponseBody = empty ? string.Empty : "not JSON";
            var response = await Invoke(mode);
            Assert.That(response.Item1, Is.Null);
            Assert.That(response.Item2, Is.Not.Null);
            Assert.That(response.Item2.Status, Is.False);
            AssertRequest(null, null);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public async Task ServiceResultIsNotRewrittenAsSuccess(int mode)
        {
            _handler.ResponseBody = "{\"result\":\"UNKNOWN\",\"data\":[]}";
            var response = await Invoke(mode);
            Assert.That(response.Item2, Is.Null);
            Assert.That(response.Item1.Result, Is.EqualTo("UNKNOWN"));
            Assert.That(response.Item1.Data, Is.Empty);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ExamplePassesCallerFiltersWithoutPrintingThem(bool asynchronous)
        {
            var parameters = new MemberConfigurationSettingsParameters
            {
                Mcs = "fixture selector+&",
                ConfigKey = "fixture filter/\u00e9"
            };
            var response = await Invoke(asynchronous ? 3 : 2, parameters);
            Assert.That(response.Item2, Is.Null);
            AssertRequest(parameters.Mcs, parameters.ConfigKey);
            Assert.That(_output.ToString(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExampleRequiresCredentialsBeforeSending(bool asynchronous)
        {
            Environment.SetEnvironmentVariable("ROUTE4ME_API_KEY", null);
            Assert.ThrowsAsync<InvalidOperationException>(async () => { await Invoke(asynchronous ? 3 : 2); });
            Assert.That(_handler.RequestCount, Is.Zero);
            Assert.That(_output.ToString(), Is.Empty);
        }

        private static async Task<Tuple<MemberConfigurationSettingsResponse, ResultResponse>> Invoke(int mode, MemberConfigurationSettingsParameters parameters = null)
        {
            if (mode == 3) return await MemberConfigurationSettingsExample.ReadAsync(parameters?.Mcs, parameters?.ConfigKey);
            if (mode == 2)
            {
                var response = MemberConfigurationSettingsExample.Read(parameters?.Mcs, parameters?.ConfigKey, out var error);
                return Tuple.Create(response, error);
            }
            var manager = new MemberConfigurationManagerV5("unused");
            if (mode == 1) return await manager.GetMemberConfigurationSettingsAsync(parameters);
            var settings = manager.GetMemberConfigurationSettings(parameters, out var settingsError);
            return Tuple.Create(settings, settingsError);
        }

        private void AssertRequest(string mcs, string key)
        {
            Assert.That(_handler.RequestCount, Is.EqualTo(1));
            Assert.That(_handler.Uri.GetLeftPart(UriPartial.Authority), Is.EqualTo(Origin));
            Assert.That(_handler.Uri.AbsolutePath, Is.EqualTo("/modules/webapi/v5.0/member-configuration-settings/"));
            Assert.That(_handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(_handler.Authorization, Is.EqualTo("Bearer unused"));
            Assert.That(_handler.RequestBody, Is.Null);
            var query = HttpUtility.ParseQueryString(_handler.Uri.Query);
            Assert.That(query["api_key"], Is.Null);
            Assert.That(query["mcs"], Is.EqualTo(mcs));
            Assert.That(query["config_key"], Is.EqualTo(key));
            int expectedCount = (mcs == null ? 0 : 1) + (key == null ? 0 : 1);
            Assert.That(query.AllKeys.Count(name => !string.IsNullOrEmpty(name)), Is.EqualTo(expectedCount));
        }

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
            public string ResponseBody { get; set; } = "{\"result\":\"OK\",\"data\":[]}";
            public bool ConnectionContent { get; set; }
            public int RequestCount { get; private set; }
            public HttpMethod Method { get; private set; }
            public Uri Uri { get; private set; }
            public string RequestBody { get; private set; }
            public string Authorization { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                Method = request.Method;
                Uri = request.RequestUri;
                Authorization = request.Headers.Authorization?.ToString();
                RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                var bytes = Encoding.UTF8.GetBytes(ResponseBody);
                HttpContent content = ConnectionContent
                    ? new HttpConnectionResponseContent(bytes)
                    : new StreamContent(new MemoryStream(bytes));
                return new HttpResponseMessage(Status) { Content = content };
            }
        }

        // Exercises the platform-content path without a live connection.
        private sealed class HttpConnectionResponseContent : ByteArrayContent
        {
            public HttpConnectionResponseContent(byte[] bytes) : base(bytes)
            {
            }
        }
    }
}