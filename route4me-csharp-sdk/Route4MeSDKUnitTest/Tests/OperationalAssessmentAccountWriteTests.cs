using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Route4MeSDKTest.Examples.OperationalAssessment;
using Route4MeSDKLibrary;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture, NonParallelizable]
    public class OperationalAssessmentAccountWriteTests
    {
        private Func<HttpMessageHandler> previous;
        private RecordingHandler handler;
        private OperationalAssessmentAccountManager manager;

        [SetUp]
        public void SetUp()
        {
            previous = Route4MeConfig.HttpMessageHandlerFactory;
            handler = new RecordingHandler();
            Route4MeConfig.HttpMessageHandlerFactory = () => handler;
            manager = new OperationalAssessmentAccountManager("sample&key");
        }

        [TearDown]
        public void TearDown()
        {
            Route4MeConfig.HttpMessageHandlerFactory = previous;
            manager.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LoginSendsOnlyCredentialJsonAndPreservesResponse(bool useAsync)
        {
            handler.Json = "{\"user\":{\"enabled\":false},\"token\":\"fixture\",\"future\":[null,\"2020-01-01T00:00:00Z\"]}";
            using (var keyless = new OperationalAssessmentAccountManager())
            {
                var reply = useAsync ? await keyless.LoginUserAsync("f@example.invalid", "pw\0+\"") : manager.LoginUser("f@example.invalid", "pw\0+\"");
                Assert.That((string)reply["token"], Is.EqualTo("fixture"));
                Assert.That(reply["future"][1].Type, Is.EqualTo(JTokenType.String));
                Assert.That((bool)reply["user"]["enabled"], Is.False);
            }
            Assert.That(handler.Url, Is.EqualTo("https://oa.route4me.com/api/v1/user/login"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.Media, Is.EqualTo("application/json"));
            Assert.That(JToken.DeepEquals(JObject.Parse(handler.Body), new JObject { ["email"] = "f@example.invalid", ["password"] = "pw\0+\"" }), Is.True);
            Assert.That(handler.Cookie, Is.Null);
            Assert.That(handler.HasKeyHeader, Is.False);
        }

        [TestCase(false, 200, "")]
        [TestCase(true, 204, "")]
        [TestCase(false, 200, "false")]
        [TestCase(true, 200, "{\"done\":true}")]
        public async Task LogoutSendsOneExplicitCookieAndAcceptsEmptyOrJson(bool useAsync, int status, string body)
        {
            handler.Status = (HttpStatusCode)status;
            handler.Json = body;
            var result = useAsync ? await manager.LogoutUserAsync("session=one; a=b") : manager.LogoutUser("session=one; a=b");
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(handler.Url, Is.EqualTo("https://oa.route4me.com/api/v1/user/logout"));
            Assert.That(handler.Cookie, Is.EqualTo("session=one; a=b"));
            Assert.That(handler.HasKeyHeader, Is.False);
            Assert.That(handler.Body, Is.Null);
            Assert.That(handler.Calls, Is.EqualTo(1));
            if (body.Length == 0) Assert.That(result, Is.Null);
            else Assert.That(JToken.DeepEquals(result, JToken.Parse(body)), Is.True);
            manager.LogoutUser();
            Assert.That(handler.Cookie, Is.Null);
        }

        [TestCase("register", false)]
        [TestCase("register", true)]
        [TestCase("admin", false)]
        [TestCase("admin", true)]
        [TestCase("affiliate", false)]
        [TestCase("affiliate", true)]
        [TestCase("participant", false)]
        [TestCase("participant", true)]
        public async Task WritesExactDirectoryObjectAndPreservesEnvelope(string operation, bool useAsync)
        {
            const string id = "001 /+";
            var fields = JObject.Parse("{\"active\":false,\"unknown\":[null,6000000000]}");
            var original = fields.DeepClone();
            handler.Status = HttpStatusCode.Created;
            handler.Json = "{\"data\":{\"id\":\"opaque\"},\"metadata\":{\"n\":7000000000},\"extra\":null}";
            string resource;
            JObject result;
            switch (operation)
            {
                case "register":
                    resource = "participants/register";
                    result = useAsync ? await manager.RegisterParticipantAsync(fields) : manager.RegisterParticipant(fields);
                    break;
                case "admin":
                    resource = "admins/001%20%2F%2B";
                    result = useAsync ? await manager.UpdateAdminAsync(id, fields) : manager.UpdateAdmin(id, fields);
                    break;
                case "affiliate":
                    resource = "affiliates/001%20%2F%2B";
                    result = useAsync ? await manager.UpdateAffiliateAsync(id, fields) : manager.UpdateAffiliate(id, fields);
                    break;
                default:
                    resource = "participants/001%20%2F%2B";
                    result = useAsync ? await manager.UpdateParticipantAsync(id, fields) : manager.UpdateParticipant(id, fields);
                    break;
            }
            Assert.That(handler.Method, Is.EqualTo(operation == "register" ? HttpMethod.Post : HttpMethod.Put));
            Assert.That(handler.Url, Is.EqualTo("https://oa.route4me.com/api/v1/user/" + resource + "?api_key=sample%26key"));
            Assert.That(handler.Cookie, Is.Null);
            Assert.That(handler.HasKeyHeader, Is.False);
            Assert.That(JToken.DeepEquals(JObject.Parse(handler.Body), original), Is.True);
            Assert.That(JToken.DeepEquals(fields, original), Is.True);
            Assert.That((long)result["metadata"]["n"], Is.EqualTo(7000000000L));
            Assert.That(result["extra"].Type, Is.EqualTo(JTokenType.Null));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task GeofenceIsMultipartAndReturnsUnchangedBytes(bool useAsync)
        {
            handler.Raw = new byte[] { 0, 255, 17 };
            using (var account = new AccountGeofenceSettingsManager("main&key"))
            {
                var result = useAsync ? await account.UpdateGeofenceSettingsAsync("poly+\0", "", "17?") : account.UpdateGeofenceSettings("poly+\0", "", "17?");
                Assert.That(result, Is.EqualTo(handler.Raw));
                handler.Raw = new byte[0];
                Assert.That(account.UpdateGeofenceSettings("", "", ""), Is.Empty);
                Assert.That(handler.Form["geofence_size"], Is.Empty);
            }
            Assert.That(handler.Url, Is.EqualTo("https://api.route4me.com/actions/myAccount_settings_action.php?api_key=main%26key"));
            Assert.That(handler.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.Media, Is.EqualTo("multipart/form-data"));
            Assert.That(handler.FirstForm, Is.EquivalentTo(new Dictionary<string, string>
                { ["geofence_type"] = "poly+\0", ["geofence_size"] = "", ["geofence_time_on_site"] = "17?" }));
            Assert.That(handler.Cookie, Is.Null);
        }

        [TestCase(0)]
        [TestCase(9)]
        [TestCase(31)]
        [TestCase(127)]
        public void RejectsControlCharactersInCookieBeforeAnyTransfer(int character)
        {
            var error = Assert.Throws<ArgumentException>(() => manager.LogoutUser("private=" + (char)character));
            Assert.That(error.Message, Does.Not.Contain("private="));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase(null, "p")]
        [TestCase("", "p")]
        [TestCase("e", null)]
        [TestCase("e", "")]
        public void RejectsMissingLoginFields(string email, string password)
        {
            Assert.Throws<ArgumentException>(() => manager.LoginUser(email, password));
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void RejectsMissingDirectoryKeyFieldsAndRelativePaths()
        {
            using (var keyless = new OperationalAssessmentAccountManager())
                Assert.Throws<InvalidOperationException>(() => keyless.RegisterParticipant(new JObject()));
            Assert.Throws<ArgumentNullException>(() => manager.RegisterParticipant(null));
            Assert.Throws<ArgumentException>(() => manager.UpdateAdmin("", new JObject()));
            Assert.Throws<ArgumentException>(() => manager.UpdateAffiliate("..", new JObject()));
            Assert.That(handler.Calls, Is.Zero);
        }

        [TestCase("login", "{\"user\":{}}")]
        [TestCase("login", "{\"user\":[],\"token\":\"x\"}")]
        [TestCase("login", "{\"user\":{},\"user\":{},\"token\":\"x\"}")]
        [TestCase("register", "{\"data\":[]}")]
        [TestCase("register", "{\"data\":{}} trailing")]
        [TestCase("logout", "not-json")]
        public void InvalidSuccessResponsesRaiseParseErrors(string operation, string body)
        {
            handler.Json = body;
            Assert.Catch<JsonException>(() => Invoke(operation));
        }

        [TestCase("login")]
        [TestCase("register")]
        [TestCase("logout")]
        [TestCase("geofence")]
        public void RedirectStopsAfterFirstResponse(string operation)
        {
            handler.Status = HttpStatusCode.TemporaryRedirect;
            Assert.Throws<HttpRequestException>(() => Invoke(operation));
            Assert.That(handler.Calls, Is.EqualTo(1));
        }

        [Test]
        public void ServiceErrorIsAvailableWithoutEchoingItInTheExceptionMessage()
        {
            handler.Json = "{\"errors\":[\"private-field\"],\"extra\":true}";
            var ex = Assert.Throws<OperationalAssessmentAccountException>(() => manager.LoginUser("e", "p"));
            Assert.That(ex.Message, Does.Not.Contain("private-field"));
            Assert.That((bool)ex.Response["extra"], Is.True);
            Assert.That((string)ex.Response["errors"][0], Is.EqualTo("private-field"));
        }

        [Test]
        public void CanceledRequestsAreNotRetried()
        {
            var canceled = new CancellationToken(true);
            Assert.CatchAsync<OperationCanceledException>(() => manager.RegisterParticipantAsync(new JObject(), canceled));
            Assert.That(handler.Calls, Is.Zero);
        }

        [Test]
        public void RealTransportDisablesRedirectsAndCookieStorage()
        {
            using (var transport = new HttpClientHandler { AllowAutoRedirect = true, UseCookies = true })
            {
                Route4MeConfig.HttpMessageHandlerFactory = () => transport;
                using (var account = new OperationalAssessmentAccountManager())
                {
                    Assert.That(transport.AllowAutoRedirect, Is.False);
                    Assert.That(transport.UseCookies, Is.False);
                }
            }
        }

        [Test]
        public async Task CallableExamplesUseAllSevenPublicOperations()
        {
            handler.Json = "{\"user\":{},\"token\":\"sample\",\"data\":{}}";
            await AccountWriteExamples.LoginAsync(manager, "f@example.invalid", "sample");
            await AccountWriteExamples.EndSessionAsync(manager, "sample=value");
            await AccountWriteExamples.RegisterAsync(manager, new JObject());
            await AccountWriteExamples.ChangeAdminLocaleAsync(manager, "a", "en");
            await AccountWriteExamples.ChangeAffiliateStatusAsync(manager, "b", false);
            await AccountWriteExamples.UpdateParticipantAsync(manager, "c", new JObject());
            using (var account = new AccountGeofenceSettingsManager("main"))
                await AccountWriteExamples.ChangeGeofenceAsync(account, "round", "10", "5");
            Assert.That(handler.Calls, Is.EqualTo(7));
        }

        private void Invoke(string operation)
        {
            switch (operation)
            {
                case "login": manager.LoginUser("e", "p"); break;
                case "register": manager.RegisterParticipant(new JObject()); break;
                case "logout": manager.LogoutUser("a=b"); break;
                case "geofence":
                    using (var account = new AccountGeofenceSettingsManager("main"))
                        account.UpdateGeofenceSettings("round", "10", "5");
                    break;
            }
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public HttpStatusCode Status = HttpStatusCode.OK;
            public string Json = "{}";
            public byte[] Raw;
            public string Url, Media, Cookie, Body;
            public bool HasKeyHeader;
            public HttpMethod Method;
            public int Calls;
            public Dictionary<string, string> Form, FirstForm;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                Url = request.RequestUri.AbsoluteUri;
                Method = request.Method;
                Media = request.Content?.Headers.ContentType?.MediaType;
                HasKeyHeader = request.Headers.Contains("x-api-key");
                Cookie = request.Headers.TryGetValues("Cookie", out var cookies) ? cookies.Single() : null;
                if (request.Content is MultipartFormDataContent form)
                {
                    Form = new Dictionary<string, string>();
                    foreach (var part in form)
                        Form.Add(part.Headers.ContentDisposition.Name.Trim('"'), await part.ReadAsStringAsync());
                    if (FirstForm == null) FirstForm = Form;
                }
                else Body = request.Content == null ? null : await request.Content.ReadAsStringAsync();
                var response = new HttpResponseMessage(Status) { Content = new ByteArrayContent(Raw ?? Encoding.UTF8.GetBytes(Json)) };
                response.Headers.Location = new Uri("https://other.example.invalid/redirect");
                return response;
            }
        }
    }
}
