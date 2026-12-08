using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

namespace Route4MeSDKLibrary.Managers
{
    internal sealed class OperationalAssessmentClient : IDisposable
    {
        private const string BaseUrl = "https://oa.route4me.com/api/v1/";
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

        public async Task<T> ReadAsync<T>(string resource, CancellationToken cancellationToken) where T : class
        {
            using (var response = await client.GetAsync(BaseUrl + resource, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(json)
                    ?? throw new JsonSerializationException("Expected an Operational Assessment response.");
            }
        }

        public async Task DownloadAsync(string resource, Stream destination, CancellationToken cancellationToken)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));
            if (!destination.CanWrite)
                throw new ArgumentException("A writable destination stream is required.", nameof(destination));

            using (var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + resource))
            using (var transfer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
                // ResponseHeadersRead ends HttpClient's timeout at the headers. Include the body copy in the same deadline.
                transfer.CancelAfter(client.Timeout);
                using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, transfer.Token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        await source.CopyToAsync(destination, 81920, transfer.Token).ConfigureAwait(false);
                    }
                }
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
