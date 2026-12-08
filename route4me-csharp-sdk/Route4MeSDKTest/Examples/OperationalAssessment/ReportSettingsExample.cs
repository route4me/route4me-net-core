using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Explicitly invoked report-settings examples; writes return their response without printing records.</summary>
    public static class ReportSettingsExample
    {
        public static void PrintAvailability(string operationalAssessmentApiKey, string userId, TextWriter output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            using (var manager = new OperationalAssessmentReportSettingsManager(operationalAssessmentApiKey))
            {
                var response = manager.GetReportSettings(userId);
                output.WriteLine(response.Settings == null ? "Report settings: unavailable" : "Report settings: available");
            }
        }

        /// <summary>Creates or updates the caller's supplied settings. Invoking this method performs a write.</summary>
        public static JObject CreateOrUpdate(string operationalAssessmentApiKey, JObject payload)
        {
            using (var manager = new OperationalAssessmentReportSettingsManager(operationalAssessmentApiKey))
                return manager.CreateOrUpdateReportSettings(payload);
        }

        /// <summary>Creates or updates the caller's supplied settings. Invoking this method performs a write.</summary>
        public static async Task<JObject> CreateOrUpdateAsync(string operationalAssessmentApiKey, JObject payload,
            CancellationToken cancellationToken = default)
        {
            using (var manager = new OperationalAssessmentReportSettingsManager(operationalAssessmentApiKey))
                return await manager.CreateOrUpdateReportSettingsAsync(payload, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Resets an explicit user's custom settings to defaults. Invoking this method performs a delete.</summary>
        public static JObject ResetToDefaults(string operationalAssessmentApiKey, string userId)
        {
            using (var manager = new OperationalAssessmentReportSettingsManager(operationalAssessmentApiKey))
                return manager.DeleteReportSettings(userId);
        }

        /// <summary>Resets an explicit user's custom settings to defaults. Invoking this method performs a delete.</summary>
        public static async Task<JObject> ResetToDefaultsAsync(string operationalAssessmentApiKey, string userId,
            CancellationToken cancellationToken = default)
        {
            using (var manager = new OperationalAssessmentReportSettingsManager(operationalAssessmentApiKey))
                return await manager.DeleteReportSettingsAsync(userId, cancellationToken).ConfigureAwait(false);
        }
    }
}