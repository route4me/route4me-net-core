using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public sealed partial class Route4MeExamples
    {
        /// <summary>Reads the four report objects and writes the route comparison to a caller-owned stream.</summary>
        public static async Task<JObject> ReadAssessmentAnalysisReportsAsync(string operationalAssessmentApiKey,
            string reportId, long memberId, string originalRouteId, string analyzedRouteId,
            Stream comparisonDestination, CancellationToken cancellationToken = default)
        {
            using (var manager = new AssessmentAnalysisManager(operationalAssessmentApiKey))
            {
                var sections = new AssessmentAnalysisOptions { ShowSavings = 1, ShowBusinessSummary = 1 };
                var reports = new JObject
                {
                    ["report"] = await manager.GetAnalysisReportAsync(reportId, sections, cancellationToken),
                    ["member"] = await manager.GetMemberAnalysisSummaryAsync(memberId, sections, cancellationToken: cancellationToken),
                    ["originalRoute"] = await manager.GetOriginalRouteAnalysisSummaryAsync(originalRouteId, sections, cancellationToken: cancellationToken),
                    ["analyzedRoute"] = await manager.GetAnalyzedRouteSummaryAsync(analyzedRouteId, sections, cancellationToken)
                };
                await manager.DownloadRoutesComparisonReportAsync(analyzedRouteId, AssessmentReportFormat.Csv,
                    comparisonDestination, cancellationToken);
                return reports;
            }
        }
    }
}
