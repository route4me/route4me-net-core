using System;
using System.IO;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Explicitly invoked read; prints only whether the settings object was supplied.</summary>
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
    }
}