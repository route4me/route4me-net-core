using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>Save the Operational Assessment business summary as a PDF to the caller's stream.</summary>
        public static async Task DownloadBusinessSummaryPdfAsync(string operationalAssessmentApiKey, long memberId,
            long timestampFrom, long timestampTo, Stream destination, CancellationToken cancellationToken = default)
        {
            using (var manager = new AssessmentAnalysisManager(operationalAssessmentApiKey))
            {
                await manager.DownloadBusinessSummaryAsync(memberId, timestampFrom, timestampTo,
                    AssessmentReportFormat.Pdf, destination, cancellationToken);
            }
        }
    }
}
