using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Detects stops in a vehicle trace using Operational Assessment.</summary>
    public sealed class StopDetectionManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <summary>Creates a manager for Operational Assessment stop detection.</summary>
        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment.</param>
        public StopDetectionManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Posts the supplied vehicle trace and returns the stop-detection response object.</summary>
        /// <param name="vehicleTrace">The request body, including trace rows in their original order and numeric types.</param>
        /// <returns>The response object with fractional JSON numbers read as .NET decimals.</returns>
        public JObject DetectStops(JObject vehicleTrace)
        {
            return DetectStopsAsync(vehicleTrace).GetAwaiter().GetResult();
        }

        /// <summary>Posts the supplied vehicle trace and returns the stop-detection response object.</summary>
        /// <param name="vehicleTrace">The request body, including trace rows in their original order and numeric types.</param>
        /// <param name="cancellationToken">Cancellation for the request.</param>
        /// <returns>The response object with fractional JSON numbers read as .NET decimals.</returns>
        public Task<JObject> DetectStopsAsync(JObject vehicleTrace, CancellationToken cancellationToken = default)
        {
            if (vehicleTrace == null) throw new ArgumentNullException(nameof(vehicleTrace));
            return client.WriteAsync(HttpMethod.Post, "stops/detect", vehicleTrace, cancellationToken, FloatParseHandling.Decimal);
        }

        /// <summary>Disposes the HTTP client owned by this manager.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}
