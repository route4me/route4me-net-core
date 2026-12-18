using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads Operational Assessment analysis data.</summary>
    public sealed partial class AssessmentAnalysisManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        public AssessmentAnalysisManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Reads one page of monitoring data for the specified Unix timestamps.</summary>
        public AssessmentMonitoringPage GetAnalysisMonitoring(long start, long length, long timestampFrom, long timestampTo)
        {
            return GetAnalysisMonitoringAsync(start, length, timestampFrom, timestampTo).GetAwaiter().GetResult();
        }

        /// <summary>Reads one page, starting at the supplied zero-based offset, with the service's record counts.</summary>
        public Task<AssessmentMonitoringPage> GetAnalysisMonitoringAsync(
            long start, long length, long timestampFrom, long timestampTo, CancellationToken cancellationToken = default)
        {
            string resource = FormattableString.Invariant(
                $"analysis/monitoring?start={start}&length={length}&ts_from={timestampFrom}&ts_to={timestampTo}");
            return client.ReadAsync<AssessmentMonitoringPage>(resource, cancellationToken);
        }

        /// <summary>Writes the business summary at the destination's current position and leaves the stream open.</summary>
        public void DownloadBusinessSummary(long memberId, long timestampFrom, long timestampTo,
            AssessmentReportFormat format, Stream destination, CancellationToken cancellationToken = default)
        {
            DownloadBusinessSummaryAsync(memberId, timestampFrom, timestampTo, format, destination, cancellationToken)
                .GetAwaiter().GetResult();
        }

        /// <summary>Writes the business summary at the destination's current position and leaves the stream open.</summary>
        public Task DownloadBusinessSummaryAsync(long memberId, long timestampFrom, long timestampTo,
            AssessmentReportFormat format, Stream destination, CancellationToken cancellationToken = default)
        {
            string wireFormat;
            switch (format)
            {
                case AssessmentReportFormat.Csv:
                    wireFormat = "csv";
                    break;
                case AssessmentReportFormat.Xls:
                    wireFormat = "xls";
                    break;
                case AssessmentReportFormat.Pdf:
                    wireFormat = "pdf";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(format));
            }

            string resource = FormattableString.Invariant(
                $"analysis/download/report?member_id={memberId}&from_ts={timestampFrom}&trim_ts={timestampTo}&format={wireFormat}");
            return client.DownloadAsync(resource, destination, cancellationToken);
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
