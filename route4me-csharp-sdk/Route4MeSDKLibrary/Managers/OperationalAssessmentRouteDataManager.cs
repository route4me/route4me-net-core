using System;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads existing Operational Assessment route documents without projecting their nested fields.</summary>
    /// <remarks>HTTP failures throw HttpRequestException; invalid JSON or a non-object response throws JsonException.</remarks>
    public sealed class OperationalAssessmentRouteDataManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public OperationalAssessmentRouteDataManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Reads the flat actual-route document, including its raw track and trip metrics.</summary>
        /// <param name="analyzedRouteId">The existing analyzed-route ID, without URL encoding.</param>
        public JObject GetActualRouteData(string analyzedRouteId)
        {
            return GetActualRouteDataAsync(analyzedRouteId).GetAwaiter().GetResult();
        }

        /// <summary>Reads the flat actual-route document, including its raw track and trip metrics.</summary>
        /// <param name="analyzedRouteId">The existing analyzed-route ID, without URL encoding.</param>
        /// <param name="cancellationToken">Cancels the HTTP request.</param>
        public Task<JObject> GetActualRouteDataAsync(string analyzedRouteId, CancellationToken cancellationToken = default)
        {
            return ReadAsync("route-data-proxy/actual/", analyzedRouteId, nameof(analyzedRouteId), cancellationToken);
        }

        /// <summary>Reads the complete combined-route document, retaining both data and metadata.</summary>
        /// <param name="analyzedRouteId">The existing analyzed-route ID, without URL encoding.</param>
        public JObject GetCombinedRouteData(string analyzedRouteId)
        {
            return GetCombinedRouteDataAsync(analyzedRouteId).GetAwaiter().GetResult();
        }

        /// <summary>Reads the complete combined-route document, retaining both data and metadata.</summary>
        /// <param name="analyzedRouteId">The existing analyzed-route ID, without URL encoding.</param>
        /// <param name="cancellationToken">Cancels the HTTP request.</param>
        public Task<JObject> GetCombinedRouteDataAsync(string analyzedRouteId, CancellationToken cancellationToken = default)
        {
            return ReadAsync("route-data-proxy/combined/", analyzedRouteId, nameof(analyzedRouteId), cancellationToken);
        }

        /// <summary>Reads the flat optimized-route document for an existing route.</summary>
        /// <param name="routeId">The existing route ID, without URL encoding.</param>
        public JObject GetRouteData(string routeId)
        {
            return GetRouteDataAsync(routeId).GetAwaiter().GetResult();
        }

        /// <summary>Reads the flat optimized-route document for an existing route.</summary>
        /// <param name="routeId">The existing route ID, without URL encoding.</param>
        /// <param name="cancellationToken">Cancels the HTTP request.</param>
        public Task<JObject> GetRouteDataAsync(string routeId, CancellationToken cancellationToken = default)
        {
            return ReadAsync("route-data-proxy/", routeId, nameof(routeId), cancellationToken);
        }

        private Task<JObject> ReadAsync(string resource, string id, string parameterName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(id) || id == "." || id == "..")
                throw new ArgumentException("An existing route identifier is required.", parameterName);

            return client.ReadAsync<JObject>(resource + Uri.EscapeDataString(id), cancellationToken,
                new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
        }

        /// <summary>Disposes the HTTP client owned by this manager.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}