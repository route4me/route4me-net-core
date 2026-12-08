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
        {
            if (string.IsNullOrWhiteSpace(operationalAssessmentApiKey))
                throw new ArgumentException("An Operational Assessment API key is required.", nameof(operationalAssessmentApiKey));

            var handler = Route4MeConfig.HttpMessageHandlerFactory?.Invoke()
                ?? new HttpClientHandler { AllowAutoRedirect = false };
            client = new HttpClient(handler) { Timeout = Route4MeConfig.HttpTimeout };
            try
            {
                client.DefaultRequestHeaders.Add("x-api-key", operationalAssessmentApiKey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        public async Task<T> ReadAsync<T>(string resource, CancellationToken cancellationToken,
            JsonSerializerSettings settings = null) where T : class
        {
            using (var response = await client.GetAsync("https://oa.route4me.com/api/v1/" + resource, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(json, settings)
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
