using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    public sealed partial class AssessmentAnalysisManager
    {
        /// <summary>Gets the full generated report identified by the activity feed.</summary>
        public JObject GetAnalysisReport(string reportId, AssessmentAnalysisOptions options = null)
            => GetAnalysisReportAsync(reportId, options).GetAwaiter().GetResult();

        public Task<JObject> GetAnalysisReportAsync(string reportId, AssessmentAnalysisOptions options = null,
            CancellationToken cancellationToken = default)
            => ReadReportAsync("report/" + EscapeId(reportId, nameof(reportId)), options, null, null, null, cancellationToken);

        /// <summary>Gets a member's analysis summary with optional Unix timestamp filters.</summary>
        public JObject GetMemberAnalysisSummary(long memberId, AssessmentAnalysisOptions options = null,
            long? fromTimestamp = null, long? trimTimestamp = null)
            => GetMemberAnalysisSummaryAsync(memberId, options, fromTimestamp, trimTimestamp).GetAwaiter().GetResult();

        public Task<JObject> GetMemberAnalysisSummaryAsync(long memberId, AssessmentAnalysisOptions options = null,
            long? fromTimestamp = null, long? trimTimestamp = null, CancellationToken cancellationToken = default)
            => ReadReportAsync("summary", options, memberId, fromTimestamp, trimTimestamp, cancellationToken);

        /// <summary>Gets the analysis summary of an original route with optional Unix timestamp filters.</summary>
        public JObject GetOriginalRouteAnalysisSummary(string originalRouteId, AssessmentAnalysisOptions options = null,
            long? fromTimestamp = null, long? trimTimestamp = null)
            => GetOriginalRouteAnalysisSummaryAsync(originalRouteId, options, fromTimestamp, trimTimestamp).GetAwaiter().GetResult();

        public Task<JObject> GetOriginalRouteAnalysisSummaryAsync(string originalRouteId, AssessmentAnalysisOptions options = null,
            long? fromTimestamp = null, long? trimTimestamp = null, CancellationToken cancellationToken = default)
            => ReadReportAsync("summary/" + EscapeId(originalRouteId, nameof(originalRouteId)), options, null,
                fromTimestamp, trimTimestamp, cancellationToken);

        /// <summary>Gets the analysis summary for a particular analyzed route.</summary>
        public JObject GetAnalyzedRouteSummary(string analyzedRouteId, AssessmentAnalysisOptions options = null)
            => GetAnalyzedRouteSummaryAsync(analyzedRouteId, options).GetAwaiter().GetResult();

        public Task<JObject> GetAnalyzedRouteSummaryAsync(string analyzedRouteId, AssessmentAnalysisOptions options = null,
            CancellationToken cancellationToken = default)
            => ReadReportAsync("route/" + EscapeId(analyzedRouteId, nameof(analyzedRouteId)), options, null, null, null, cancellationToken);

        /// <summary>Streams a CSV or Excel comparison report into the open destination at its current position.</summary>
        public void DownloadRoutesComparisonReport(string analyzedRouteId, AssessmentReportFormat format,
            Stream destination, CancellationToken cancellationToken = default)
            => DownloadRoutesComparisonReportAsync(analyzedRouteId, format, destination, cancellationToken).GetAwaiter().GetResult();

        public Task DownloadRoutesComparisonReportAsync(string analyzedRouteId, AssessmentReportFormat format,
            Stream destination, CancellationToken cancellationToken = default)
        {
            string id = EscapeId(analyzedRouteId, nameof(analyzedRouteId));
            string resource = "analysis/routes_comparison/" + id + "/download/report?analyzed_route_id=" + id + "&format=";
            switch (format)
            {
                case AssessmentReportFormat.Csv:
                    return client.DownloadAsync(resource + "csv", destination, cancellationToken, "text/csv");
                case AssessmentReportFormat.Xls:
                    return client.DownloadAsync(resource + "xls", destination, cancellationToken,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                default:
                    throw new ArgumentOutOfRangeException(nameof(format), "Comparison reports support CSV and XLS.");
            }
        }

        private async Task<JObject> ReadReportAsync(string resource, AssessmentAnalysisOptions options, long? memberId,
            long? fromTimestamp, long? trimTimestamp, CancellationToken cancellationToken)
        {
            var query = new List<string>();
            AddNumber(query, "member_id", memberId);
            AddNumber(query, "from_ts", fromTimestamp);
            AddNumber(query, "trim_ts", trimTimestamp);
            AddNumber(query, "show_savings", options?.ShowSavings);
            AddNumber(query, "show_business_summary", options?.ShowBusinessSummary);
            AddNumber(query, "show_location_analysis_summary", options?.ShowLocationAnalysisSummary);
            AddNumber(query, "show_location_analysis", options?.ShowLocationAnalysis);
            AddNumber(query, "show_detailed_routes_analysis", options?.ShowDetailedRoutesAnalysis);
            if (query.Count > 0)
                resource += "?" + string.Join("&", query);
            var settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };
            var result = await client.ReadAsync<JObject>("analysis/" + resource, cancellationToken, settings, useQueryKey: true)
                .ConfigureAwait(false);
            if (result["error"]?.Type == JTokenType.String && result["code"]?.Type == JTokenType.String)
                throw new AssessmentAnalysisException(result);
            return result;
        }

        private static void AddNumber(List<string> query, string name, long? value)
        {
            if (value.HasValue)
                query.Add(name + "=" + value.Value.ToString(CultureInfo.InvariantCulture));
        }

        private static string EscapeId(string value, string parameter)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "." || value == "..")
                throw new ArgumentException("Supply a nonempty ID other than a relative path segment.", parameter);
            return Uri.EscapeDataString(value);
        }
    }
}
