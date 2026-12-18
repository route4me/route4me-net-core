using System;
using System.IO;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    /// <summary>Explicitly reads seven statistics resources and prints only returned bucket counts.</summary>
    public static class StatisticsExample
    {
        public static void PrintBucketCounts(string operationalAssessmentApiKey,
            OperationalAssessmentStatisticsQuery query, TextWriter output)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            if (output == null) throw new ArgumentNullException(nameof(output));
            using (var manager = new OperationalAssessmentStatisticsManager(operationalAssessmentApiKey))
            {
                output.WriteLine("GPS track buckets: " + manager.GetGpsTrackStatistics(query).Length);
                output.WriteLine("Analysis session buckets: " + manager.GetAnalysisSessionStatistics(query).Length);
                output.WriteLine("Detected depot buckets: " + manager.GetDepotDetectionStatistics(query).Length);
                output.WriteLine("Created route buckets: " + manager.GetRouteCreationStatistics(query).Length);
                output.WriteLine("Route destination buckets: " + manager.GetRouteDestinationStatistics(query).Length);
                output.WriteLine("Detected stop buckets: " + manager.GetStopDetectionStatistics(query).Length);
                output.WriteLine("Telematics connection buckets: " + manager.GetTelematicsConnectionStatistics(query).Length);
            }
        }
    }
}