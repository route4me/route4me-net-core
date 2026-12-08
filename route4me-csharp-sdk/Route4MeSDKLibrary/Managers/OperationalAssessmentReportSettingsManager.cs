using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads a user's report settings from Operational Assessment.</summary>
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
            if (string.IsNullOrWhiteSpace(userId))
                throw new ArgumentException("A user ID is required.", nameof(userId));

            return client.ReadAsync<OperationalAssessmentReportSettings>(
                "report/settings/?user_id=" + Uri.EscapeDataString(userId), cancellationToken);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}