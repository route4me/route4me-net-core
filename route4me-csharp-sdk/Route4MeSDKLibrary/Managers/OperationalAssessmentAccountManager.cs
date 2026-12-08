using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Operational Assessment sessions, participant registration and directory updates.</summary>
    public sealed class OperationalAssessmentAccountManager : IDisposable
    {
        private const string UserUrl = "https://oa.route4me.com/api/v1/user/";
        private readonly string apiKey;
        private readonly HttpClient client;

        /// <param name="operationalAssessmentApiKey">Required for directory writes. Login and logout use no API key.</param>
        public OperationalAssessmentAccountManager(string operationalAssessmentApiKey = null)
        {
            apiKey = operationalAssessmentApiKey;
            client = AccountHttpClient.Create();
        }

        public JObject LoginUser(string email, string password) => LoginUserAsync(email, password).GetAwaiter().GetResult();

        public async Task<JObject> LoginUserAsync(string email, string password, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(email)) throw new ArgumentException("An email is required.", nameof(email));
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("A password is required.", nameof(password));
            var credentials = new JObject { ["email"] = email, ["password"] = password };
            var result = await SendAsync(HttpMethod.Post, "login", credentials, null, false, cancellationToken).ConfigureAwait(false);
            if (!(result is JObject obj) || !(obj["user"] is JObject) || obj["token"]?.Type != JTokenType.String)
                throw new JsonSerializationException("Expected an Operational Assessment user and token.");
            return obj;
        }

        /// <summary>Ends the supplied session in one request. An empty successful body returns null.</summary>
        public JToken LogoutUser(string sessionCookie = null) => LogoutUserAsync(sessionCookie).GetAwaiter().GetResult();

        public Task<JToken> LogoutUserAsync(string sessionCookie = null, CancellationToken cancellationToken = default)
        {
            if (sessionCookie != null && sessionCookie.Any(c => c < ' ' || c == 127))
                throw new ArgumentException("The session cookie contains a control character.", nameof(sessionCookie));
            return SendAsync(HttpMethod.Get, "logout", null, sessionCookie, true, cancellationToken);
        }

        public JObject RegisterParticipant(JObject fields) => RegisterParticipantAsync(fields).GetAwaiter().GetResult();
        public Task<JObject> RegisterParticipantAsync(JObject fields, CancellationToken cancellationToken = default)
            => WriteDirectoryAsync(HttpMethod.Post, "participants/register", fields, cancellationToken);

        public JObject UpdateAdmin(string adminId, JObject fields) => UpdateAdminAsync(adminId, fields).GetAwaiter().GetResult();
        public Task<JObject> UpdateAdminAsync(string adminId, JObject fields, CancellationToken cancellationToken = default)
            => WriteDirectoryAsync(HttpMethod.Put, "admins/" + EncodeId(adminId, nameof(adminId)), fields, cancellationToken);

        public JObject UpdateAffiliate(string affiliateId, JObject fields) => UpdateAffiliateAsync(affiliateId, fields).GetAwaiter().GetResult();
        public Task<JObject> UpdateAffiliateAsync(string affiliateId, JObject fields, CancellationToken cancellationToken = default)
            => WriteDirectoryAsync(HttpMethod.Put, "affiliates/" + EncodeId(affiliateId, nameof(affiliateId)), fields, cancellationToken);

        public JObject UpdateParticipant(string participantId, JObject fields)
            => UpdateParticipantAsync(participantId, fields).GetAwaiter().GetResult();
        public Task<JObject> UpdateParticipantAsync(string participantId, JObject fields, CancellationToken cancellationToken = default)
            => WriteDirectoryAsync(HttpMethod.Put, "participants/" + EncodeId(participantId, nameof(participantId)), fields, cancellationToken);

        private async Task<JObject> WriteDirectoryAsync(HttpMethod method, string resource, JObject fields, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("An Operational Assessment API key is required.");
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            var reply = await SendAsync(method, resource + "?api_key=" + Uri.EscapeDataString(apiKey), fields, null, false, cancellationToken)
                .ConfigureAwait(false);
            if (!(reply is JObject obj) || !(obj["data"] is JObject))
                throw new JsonSerializationException("Expected an Operational Assessment directory response with a data object.");
            return obj;
        }

        private async Task<JToken> SendAsync(HttpMethod method, string resource, JObject fields, string cookie, bool allowEmpty,
            CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(method, UserUrl + resource))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (fields != null) request.Content = new StringContent(fields.ToString(Formatting.None), Encoding.UTF8, "application/json");
                if (!string.IsNullOrEmpty(cookie)) request.Headers.Add("Cookie", cookie);
                using (var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    string raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (allowEmpty && raw.Length == 0) return null;
                    using (var reader = new JsonTextReader(new StringReader(raw)) { DateParseHandling = DateParseHandling.None })
                    {
                        var result = JToken.ReadFrom(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                        if (reader.Read()) throw new JsonSerializationException("Unexpected content after the account response.");
                        if (result is JObject obj && obj.Property("errors") != null)
                            throw new OperationalAssessmentAccountException(obj);
                        return result;
                    }
                }
            }
        }

        private static string EncodeId(string value, string parameter)
        {
            if (string.IsNullOrEmpty(value) || value == "." || value == "..")
                throw new ArgumentException("An ID other than a relative path segment is required.", parameter);
            return Uri.EscapeDataString(value);
        }

        public void Dispose() => client.Dispose();
    }

    /// <summary>The service returned an error object. Its fields are available without including them in the exception message.</summary>
    public sealed class OperationalAssessmentAccountException : InvalidOperationException
    {
        public JObject Response { get; }

        internal OperationalAssessmentAccountException(JObject response) : base("Operational Assessment reported an account operation error.")
        {
            Response = response;
        }
    }

    internal static class AccountHttpClient
    {
        // Cookies are supplied only by the logout caller. Never repeat account writes on redirects.
        public static HttpClient Create()
        {
            var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke() ?? new HttpClientHandler();
            var inner = handler;
            while (inner is DelegatingHandler wrapper && wrapper.InnerHandler != null) inner = wrapper.InnerHandler;
            if (inner is HttpClientHandler transport)
            {
                transport.AllowAutoRedirect = false;
                transport.UseCookies = false;
            }
            return new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
        }
    }
}
