using System;
using System.Net.Http;
using System.Threading.Tasks;

using Route4MeSDKLibrary;

namespace Route4MeSDK
{
    public sealed partial class Route4MeManager
    {
        /// <summary>Returns the legacy distance service's response text for two addresses.</summary>
        /// <example><code>
        /// var text = manager.CalculateDistance("100 Main St, Trenton, NJ", "200 Broad St, Newark, NJ", out var error);
        /// </code></example>
        public string CalculateDistance(string start, string end, out string errorString)
        {
            var result = CalculateDistanceAsync(start, end).GetAwaiter().GetResult();
            errorString = result.Item2;
            return result.Item1;
        }

        /// <summary>Returns the unmodified response text and an empty error on success.</summary>
        public async Task<Tuple<string, string>> CalculateDistanceAsync(string start, string end)
        {
            if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                return Tuple.Create<string, string>(null, "A start address and an end address are required.");
            if (string.IsNullOrWhiteSpace(_mApiKey))
                return Tuple.Create<string, string>(null, "A Route4Me API key is required.");

            const string endpoint = R4MEInfrastructureSettings.MainHost + "/api/distance.php";
            var query = "?api_key=" + Uri.EscapeDataString(_mApiKey) +
                        "&start=" + Uri.EscapeDataString(start) +
                        "&end=" + Uri.EscapeDataString(end);

            try
            {
                using (var holder = HttpClientHolderManager.AcquireHttpClientHolder(endpoint))
                using (var response = await holder.HttpClient.GetAsync(query).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return Tuple.Create<string, string>(null, $"Distance request failed (HTTP {(int)response.StatusCode}).");

                    var text = response.Content == null ? string.Empty : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return Tuple.Create(text, string.Empty);
                }
            }
            catch (HttpRequestException)
            {
                return Tuple.Create<string, string>(null, "Distance request failed.");
            }
            catch (OperationCanceledException)
            {
                return Tuple.Create<string, string>(null, "Distance request was canceled or timed out.");
            }
        }
    }
}
