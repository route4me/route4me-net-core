using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>Read a single page of analysis monitoring for a period in Unix seconds.</summary>
        public static async Task<AssessmentMonitoringPage> ReadAnalysisMonitoringAsync(
            string operationalAssessmentApiKey, long start, long length, long timestampFrom, long timestampTo,
            CancellationToken cancellationToken = default)
        {
            using (var manager = new AssessmentAnalysisManager(operationalAssessmentApiKey))
            {
                return await manager.GetAnalysisMonitoringAsync(start, length, timestampFrom, timestampTo, cancellationToken);
            }
        }
    }
}
