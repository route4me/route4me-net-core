using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

namespace Route4MeSDKLibrary.Managers
{
    internal sealed class OperationalAssessmentClient : IDisposable
    {
        private readonly HttpClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public OperationalAssessmentClient(string operationalAssessmentApiKey)
            : this("x-api-key", operationalAssessmentApiKey, nameof(operationalAssessmentApiKey))
        {
        }

        public static OperationalAssessmentClient ForSessionToken(string sessionToken)
        {
            return new OperationalAssessmentClient("x-auth-token", sessionToken, nameof(sessionToken));
        }

        private OperationalAssessmentClient(string header, string credential, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(credential) || credential.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                throw new ArgumentException("A valid Operational Assessment credential is required.", parameterName);

            var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke()
                ?? new HttpClientHandler { AllowAutoRedirect = false };
            client = new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
            try
            {
                client.DefaultRequestHeaders.Add(header, credential);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        public async Task<T> ReadAsync<T>(string resource, CancellationToken cancellationToken) where T : class
        {
            using (var response = await client.GetAsync("https://oa.route4me.com/api/v1/" + resource, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(json)
                    ?? throw new JsonSerializationException("Expected an Operational Assessment response.");
            }
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }

    internal sealed class OperationalAssessmentList<T>
    {
        [JsonProperty("data", Required = Required.Always)]
        public T[] Data { get; set; }
    }
}
