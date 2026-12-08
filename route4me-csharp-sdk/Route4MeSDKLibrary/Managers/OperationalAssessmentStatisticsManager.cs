using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.QueryTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the seven documented Operational Assessment statistics resources.</summary>
    public sealed class OperationalAssessmentStatisticsManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public OperationalAssessmentStatisticsManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        public OperationalAssessmentCount[] GetGpsTrackStatistics(OperationalAssessmentStatisticsQuery query)
        {
            return GetGpsTrackStatisticsAsync(query).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetGpsTrackStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync("gps-track/received", query, cancellationToken);
        }

        public OperationalAssessmentCount[] GetAnalysisSessionStatistics(OperationalAssessmentStatisticsQuery query)
        {
            return GetAnalysisSessionStatisticsAsync(query).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetAnalysisSessionStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync("analysis-session/created", query, cancellationToken);
        }

        /// <param name="query">Time range and optional common filters.</param>
        /// <param name="groupField">Optional group field: empty, member_id or device_id.</param>
        /// <param name="distinct">Optional distinct flag: 1, yes, true, 0, no or false.</param>
        public OperationalAssessmentCount[] GetDepotDetectionStatistics(OperationalAssessmentStatisticsQuery query,
            string groupField = null, string distinct = null)
        {
            return GetDepotDetectionStatisticsAsync(query, groupField, distinct).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetDepotDetectionStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            string groupField = null, string distinct = null, CancellationToken cancellationToken = default)
        {
            return ReadAsync("depot/detected", query, cancellationToken, groupField, distinct);
        }

        public OperationalAssessmentCount[] GetRouteCreationStatistics(OperationalAssessmentStatisticsQuery query,
            string algorithmType = null)
        {
            return GetRouteCreationStatisticsAsync(query, algorithmType).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetRouteCreationStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            string algorithmType = null, CancellationToken cancellationToken = default)
        {
            return ReadAsync("route/created", query, cancellationToken, algorithmType: algorithmType);
        }

        public OperationalAssessmentCount[] GetRouteDestinationStatistics(OperationalAssessmentStatisticsQuery query)
        {
            return GetRouteDestinationStatisticsAsync(query).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetRouteDestinationStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync("route-destination/created", query, cancellationToken);
        }

        public OperationalAssessmentCount[] GetStopDetectionStatistics(OperationalAssessmentStatisticsQuery query)
        {
            return GetStopDetectionStatisticsAsync(query).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetStopDetectionStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync("stop/detected", query, cancellationToken);
        }

        public OperationalAssessmentCount[] GetTelematicsConnectionStatistics(OperationalAssessmentStatisticsQuery query)
        {
            return GetTelematicsConnectionStatisticsAsync(query).GetAwaiter().GetResult();
        }

        public Task<OperationalAssessmentCount[]> GetTelematicsConnectionStatisticsAsync(OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync("telematic-connection/created", query, cancellationToken);
        }

        private async Task<OperationalAssessmentCount[]> ReadAsync(string resource, OperationalAssessmentStatisticsQuery query,
            CancellationToken cancellationToken, string groupField = null, string distinct = null, string algorithmType = null)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            var url = "statistics/" + resource + "/count-grouped?from_ts="
                + query.FromTimestamp.ToString(CultureInfo.InvariantCulture) + "&trim_ts="
                + query.TrimTimestamp.ToString(CultureInfo.InvariantCulture);
            url = AddParameter(url, "group_period", query.GroupPeriod);
            url = AddParameter(url, "filter_name", query.FilterName);
            url = AddParameter(url, "filter_value", query.FilterValue);
            url = AddParameter(url, "group_field", groupField);
            url = AddParameter(url, "distinct", distinct);
            url = AddParameter(url, "algorithm_type", algorithmType);
            var response = await client.ReadAsync<OperationalAssessmentList<OperationalAssessmentCount>>(url, cancellationToken).ConfigureAwait(false);
            return response.Data;
        }

        private static string AddParameter(string url, string name, string value)
        {
            return value == null ? url : url + "&" + name + "=" + Uri.EscapeDataString(value);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}