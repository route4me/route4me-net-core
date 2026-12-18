using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads, creates or updates, and resets report settings in Operational Assessment.</summary>
    public sealed class OperationalAssessmentReportSettingsManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public OperationalAssessmentReportSettingsManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <param name="userId">The raw user ID, encoded once as a query value.</param>
        public OperationalAssessmentReportSettings GetReportSettings(string userId)
        {
            return GetReportSettingsAsync(userId).GetAwaiter().GetResult();
        }

        /// <param name="userId">The raw user ID, encoded once as a query value.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        public Task<OperationalAssessmentReportSettings> GetReportSettingsAsync(string userId,
            CancellationToken cancellationToken = default)
        {
            return client.ReadAsync<OperationalAssessmentReportSettings>(
                ResourceForUser(userId), cancellationToken);
        }

        /// <summary>Creates or updates report settings with the supplied JSON object.</summary>
        /// <param name="payload">The bare request object, with documented settings, user_id and description members.
        /// No payload wrapper, defaults, or null/partial-update interpretation is added.</param>
        /// <returns>The response object, including unknown members; no logical success is inferred.</returns>
        public JObject CreateOrUpdateReportSettings(JObject payload)
        {
            return CreateOrUpdateReportSettingsAsync(payload).GetAwaiter().GetResult();
        }

        /// <summary>Creates or updates report settings with the supplied JSON object, without automatic retry.</summary>
        /// <param name="payload">The bare request object, with documented settings, user_id and description members.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>The response object, including unknown members; HTTP and JSON failures throw.</returns>
        public Task<JObject> CreateOrUpdateReportSettingsAsync(JObject payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));

            return client.WriteAsync(HttpMethod.Post, "report/settings/", payload, cancellationToken);
        }

        /// <summary>Deletes custom report settings, resetting them to default parameters.</summary>
        /// <param name="userId">The raw user ID, encoded once as a query value.</param>
        /// <returns>The response object, normally containing message. A message is not interpreted as a success flag.</returns>
        public JObject DeleteReportSettings(string userId)
        {
            return DeleteReportSettingsAsync(userId).GetAwaiter().GetResult();
        }

        /// <summary>Deletes custom report settings, resetting them to defaults, without automatic retry.</summary>
        /// <param name="userId">The raw user ID, encoded once as a query value.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>The response object, including unknown members; HTTP and JSON failures throw.</returns>
        public Task<JObject> DeleteReportSettingsAsync(string userId, CancellationToken cancellationToken = default)
        {
            return client.WriteAsync(HttpMethod.Delete, ResourceForUser(userId), null, cancellationToken);
        }

        private static string ResourceForUser(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new ArgumentException("A user ID is required.", nameof(userId));

            return "report/settings/?user_id=" + Uri.EscapeDataString(userId);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}