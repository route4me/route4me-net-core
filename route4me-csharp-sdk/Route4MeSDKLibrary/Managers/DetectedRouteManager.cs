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

        public DetectedRouteManager(string operationalAssessmentApiKey)
        {
            client = new OperationalAssessmentClient(operationalAssessmentApiKey);
        }

        /// <summary>Lists the member's detected routes between the two supplied timestamps.</summary>
        public DetectedRouteResponse GetDetectedRoutes(long memberId, long timestampFrom, long timestampTo)
        {
            return GetDetectedRoutesAsync(memberId, timestampFrom, timestampTo).GetAwaiter().GetResult();
        }

        /// <summary>Lists the member's detected routes between the two supplied timestamps.</summary>
        public Task<DetectedRouteResponse> GetDetectedRoutesAsync(long memberId, long timestampFrom, long timestampTo,
            CancellationToken cancellationToken = default)
        {
            return ReadAsync(MemberRoutes(memberId), timestampFrom, timestampTo, cancellationToken);
        }

        /// <summary>Reads the matching route rows by internal route ID, with optional timestamp bounds.</summary>
        public DetectedRouteResponse GetDetectedRoute(long memberId, string internalRouteId,
            long? timestampFrom = null, long? timestampTo = null)
        {
            return GetDetectedRouteAsync(memberId, internalRouteId, timestampFrom, timestampTo).GetAwaiter().GetResult();
        }

        /// <summary>Reads the matching route rows by internal route ID, with optional timestamp bounds.</summary>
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

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
