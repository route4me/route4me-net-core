using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads the algorithms available to Operational Assessment.</summary>
    public sealed class AssessmentAlgorithmManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        public AssessmentAlgorithmManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        public AssessmentAlgorithm[] GetSystemAlgorithms()
        {
            return GetSystemAlgorithmsAsync().GetAwaiter().GetResult();
        }

        public async Task<AssessmentAlgorithm[]> GetSystemAlgorithmsAsync(CancellationToken cancellationToken = default)
        {
            var result = await client.ReadAsync<OperationalAssessmentList<AssessmentAlgorithm>>("algos/", cancellationToken).ConfigureAwait(false);
            return result.Data;
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
