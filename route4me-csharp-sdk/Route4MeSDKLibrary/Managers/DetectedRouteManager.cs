using System;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;

namespace Route4MeSDKLibrary.Managers
{
    /// <summary>Reads routes detected for a member by Operational Assessment.</summary>
    public sealed class DetectedRouteManager : IDisposable
    {
        private readonly OperationalAssessmentClient client;

        /// <summary>Creates a manager for Operational Assessment detected-route reads.</summary>
        /// <param name="operationalAssessmentApiKey">API key issued by Operational Assessment, sent in the x-api-key header.</param>
        public DetectedRouteManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Lists the member's detected routes between the two supplied timestamps.</summary>
        /// <param name="memberId">The Route4Me member ID whose route information is requested.</param>
        /// <param name="timestampFrom">The period start timestamp, sent as timestamp_from.</param>
        /// <param name="timestampTo">The period end timestamp, sent as timestamp_to.</param>
        /// <returns>The response containing detected-route rows and additional response members.</returns>
        public DetectedRouteResponse GetDetectedRoutes(long memberId, long timestampFrom, long timestampTo)
        {
            return GetDetectedRoutesAsync(memberId, timestampFrom, timestampTo).GetAwaiter().GetResult();
        }

        /// <summary>Lists the member's detected routes between the two supplied timestamps.</summary>
        /// <param name="memberId">The Route4Me member ID whose route information is requested.</param>
        /// <param name="timestampFrom">The period start timestamp, sent as timestamp_from.</param>
        /// <param name="timestampTo">The period end timestamp, sent as timestamp_to.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>A task whose result contains detected-route rows and additional response members.</returns>
        public Task<DetectedRouteResponse> GetDetectedRoutesAsync(long memberId, long timestampFrom, long timestampTo,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync(MemberRoutes(memberId), timestampFrom, timestampTo, cancellationToken);
        }

        /// <summary>Reads the matching route rows by internal route ID, with optional timestamp bounds.</summary>
        /// <param name="memberId">The Route4Me member ID whose route information is requested.</param>
        /// <param name="internalRouteId">The internal route ID from a detected-route row, supplied as unescaped text.</param>
        /// <param name="timestampFrom">Optional period start timestamp; null omits timestamp_from.</param>
        /// <param name="timestampTo">Optional period end timestamp; null omits timestamp_to independently.</param>
        /// <returns>The response containing matching route rows and additional response members.</returns>
        public DetectedRouteResponse GetDetectedRoute(long memberId, string internalRouteId,
            long? timestampFrom = null, long? timestampTo = null)
        {
            return GetDetectedRouteAsync(memberId, internalRouteId, timestampFrom, timestampTo).GetAwaiter().GetResult();
        }

        /// <summary>Reads the matching route rows by internal route ID, with optional timestamp bounds.</summary>
        /// <param name="memberId">The Route4Me member ID whose route information is requested.</param>
        /// <param name="internalRouteId">The internal route ID from a detected-route row, supplied as unescaped text.</param>
        /// <param name="timestampFrom">Optional period start timestamp; null omits timestamp_from.</param>
        /// <param name="timestampTo">Optional period end timestamp; null omits timestamp_to independently.</param>
        /// <param name="cancellationToken">Cancellation for the HTTP request.</param>
        /// <returns>A task whose result contains matching route rows and additional response members.</returns>
        public Task<DetectedRouteResponse> GetDetectedRouteAsync(long memberId, string internalRouteId,
            long? timestampFrom = null, long? timestampTo = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(internalRouteId) || internalRouteId == "." || internalRouteId == "..")
                throw new ArgumentException("An internal route ID is required.", nameof(internalRouteId));

            string resource = MemberRoutes(memberId) + "/" + Uri.EscapeDataString(internalRouteId);
            return ReadAsync(resource, timestampFrom, timestampTo, cancellationToken);
        }

        private static string MemberRoutes(long memberId)
        {
            return FormattableString.Invariant($"audit/members/{memberId}/detected-routes");
        }

        private Task<DetectedRouteResponse> ReadAsync(string resource, long? timestampFrom, long? timestampTo,
            CancellationToken cancellationToken)
        {
            if (timestampFrom.HasValue)
                resource += FormattableString.Invariant($"?timestamp_from={timestampFrom.Value}");
            if (timestampTo.HasValue)
            {
                string separator = timestampFrom.HasValue ? "&" : "?";
                resource += FormattableString.Invariant($"{separator}timestamp_to={timestampTo.Value}");
            }
            return client.ReadAsync<DetectedRouteResponse>(resource, cancellationToken);
        }

        /// <summary>Releases the manager's HTTP client and handler.</summary>
        public void Dispose()
        {
            client.Dispose();
        }
    }
}
