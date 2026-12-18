using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads depots detected by the Operational Assessment service.</summary>
    public sealed class DetectedDepotManager : IDisposable
    {
        private const string DepotEndpoint = "https://oa.route4me.com/api/v1/depot/";
        private readonly HttpClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public DetectedDepotManager(string operationalAssessmentApiKey)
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

        /// <summary>Lists detected depots for a member, optionally filtered by algorithm ID.</summary>
        public DetectedDepot[] GetDetectedDepots(string memberId, string algorithmId = null)
        {
            return GetDetectedDepotsAsync(memberId, algorithmId).GetAwaiter().GetResult();
        }

        /// <summary>Lists detected depots for a member, optionally filtered by algorithm ID.</summary>
        public async Task<DetectedDepot[]> GetDetectedDepotsAsync(string memberId, string algorithmId = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(memberId))
                throw new ArgumentException("A member ID is required.", nameof(memberId));

            var url = DepotEndpoint + "?member_id=" + Uri.EscapeDataString(memberId);
            if (algorithmId != null) url += "&algo_id=" + Uri.EscapeDataString(algorithmId);
            var response = await ReadAsync<DetectedDepotListResponse>(url, cancellationToken).ConfigureAwait(false);
            return response.Data;
        }

        /// <summary>Gets one detected depot and its detection metadata.</summary>
        public DetectedDepotResponse GetDetectedDepot(string depotId)
        {
            return GetDetectedDepotAsync(depotId).GetAwaiter().GetResult();
        }

        /// <summary>Gets one detected depot and its detection metadata.</summary>
        public Task<DetectedDepotResponse> GetDetectedDepotAsync(string depotId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(depotId) || depotId == "." || depotId == "..")
                throw new ArgumentException("A depot ID is required.", nameof(depotId));

            return ReadAsync<DetectedDepotResponse>(DepotEndpoint + Uri.EscapeDataString(depotId), cancellationToken);
        }

        private async Task<T> ReadAsync<T>(string url, CancellationToken cancellationToken) where T : class
        {
            using (var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return JsonConvert.DeserializeObject<T>(json)
                    ?? throw new JsonSerializationException("Expected an Operational Assessment depot response.");
            }
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
