using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads Operational Assessment analysis data.</summary>
    public sealed class AssessmentAnalysisManager : IDisposable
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

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
