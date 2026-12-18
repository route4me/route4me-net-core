using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;

using Route4MeSDK.DataTypes.V5.TelematicsPlatform;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads connection resources from the production V5 telematics proxy.</summary>
    public sealed class TelematicsConnectionListManagerV5 : IDisposable
    {
        private const string Endpoint = "https://wh.route4me.com/modules/api/v5.0/telematics/connections";
        private readonly HttpClient client;

        /// <param name="apiKey">The Route4Me API credential for the Authorization bearer header.</param>
        public TelematicsConnectionListManagerV5(string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey) || apiKey.IndexOf('\r') >= 0 || apiKey.IndexOf('\n') >= 0)
                throw new ArgumentException("A bearer credential is required.", nameof(apiKey));

            var authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            client = HttpClientHolderManager.CreateNoRedirectClient();
            client.DefaultRequestHeaders.Authorization = authorization;
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>Reads one result page in the order supplied by the service.</summary>
        /// <param name="page">Optional page number, starting at 1.</param>
        /// <param name="perPage">Optional number of records per page, from 1 to 100.</param>
        public TelematicsConnectionResource[] ListConnections(long? page = null, int? perPage = null)
        {
            return ListConnectionsAsync(page, perPage).GetAwaiter().GetResult();
        }

        /// <summary>Reads one result page in the order supplied by the service.</summary>
        /// <param name="page">Optional page number, starting at 1.</param>
        /// <param name="perPage">Optional number of records per page, from 1 to 100.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <exception cref="HttpRequestException">The service returned an unsuccessful status or the transport failed.</exception>
        /// <exception cref="JsonSerializationException">The body did not contain a connection array.</exception>
        public async Task<TelematicsConnectionResource[]> ListConnectionsAsync(long? page = null, int? perPage = null,
            CancellationToken cancellationToken = default)
        {
            if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
            if (perPage < 1 || perPage > 100) throw new ArgumentOutOfRangeException(nameof(perPage));

            string url = Endpoint;
            if (page.HasValue) url += "?page=" + page.Value.ToString(CultureInfo.InvariantCulture);
            if (perPage.HasValue)
                url += (page.HasValue ? "&per_page=" : "?per_page=") + perPage.Value.ToString(CultureInfo.InvariantCulture);

            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            using (var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false))
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new HttpRequestException($"The telematics connections request returned HTTP {(int)response.StatusCode}.");

                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                try
                {
                    using (var text = new StringReader(body))
                    using (var reader = new JsonTextReader(text))
                    {
                        var serializer = JsonSerializer.Create(new JsonSerializerSettings
                        {
                            DateParseHandling = DateParseHandling.None,
                            CheckAdditionalContent = true
                        });
                        var connections = serializer.Deserialize<TelematicsConnectionResource[]>(reader);
                        if (connections != null && Array.IndexOf(connections, null) < 0)
                            return connections;
                    }
                }
                catch (JsonException)
                {
                    // The body may contain credentials. Keep response values out of the reported error.
                }
                throw new JsonSerializationException("Expected an array of telematics connection objects.");
            }
        }

        /// <summary>Releases the HTTP client and its handler.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}
