using System;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.OperationalAssessment
{
    public static class StopDetectionExample
    {
        /// <summary>Submit the supplied trace rows and return the response with its stops array.</summary>
        public static async Task<JObject> DetectAsync(string operationalAssessmentApiKey, long vehicleMedianInt,
            JArray trace, long maxDistance, CancellationToken cancellationToken = default)
        {
            if (trace == null) throw new ArgumentNullException(nameof(trace));
            var request = new JObject
            {
                ["vehicle_median_int"] = vehicleMedianInt,
                ["trace"] = trace.DeepClone(),
                ["max_distance"] = maxDistance
            };
            using (var manager = new StopDetectionManager(operationalAssessmentApiKey))
                return await manager.DetectStopsAsync(request, cancellationToken);
        }
    }
}
