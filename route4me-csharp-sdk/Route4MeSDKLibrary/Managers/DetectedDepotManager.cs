using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads depots detected by the Operational Assessment service.</summary>
    public sealed class DetectedDepotManager : IDisposable
    {
        private const string DepotEndpoint = "depot/";
        private readonly OperationalAssessmentClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public DetectedDepotManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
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
            var response = await client.ReadAsync<OperationalAssessmentList<DetectedDepot>>(url, cancellationToken).ConfigureAwait(false);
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

            return client.ReadAsync<DetectedDepotResponse>(DepotEndpoint + Uri.EscapeDataString(depotId), cancellationToken);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
