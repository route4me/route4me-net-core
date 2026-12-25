using System;

using Route4MeSDKLibrary.DataTypes.V5.RouteStatus;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Demonstrates the existing route-stop status operation without creating routes or destinations.
    /// </summary>
    public static class RouteStopStatusExample
    {
        /// <summary>
        /// Sends one status request for explicitly supplied existing destination IDs using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="destinationIds">A nonempty array of positive destination IDs selected by the caller.</param>
        /// <param name="status">A named value from the public RouteStopStatus enum.</param>
        /// <returns>Whether the SDK acknowledged the request; this does not verify each destination's resulting status.</returns>
        /// <exception cref="ArgumentException">No destination IDs were supplied.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A destination ID is not positive or the status is unsupported.</exception>
        /// <exception cref="InvalidOperationException">ROUTE4ME_API_KEY is missing.</exception>
        public static bool SetStatus(long[] destinationIds, RouteStopStatus status)
        {
            if (destinationIds == null || destinationIds.Length == 0)
                throw new ArgumentException("Supply at least one existing destination ID.", nameof(destinationIds));
            var ids = (long[])destinationIds.Clone();
            foreach (long id in ids)
            {
                if (id <= 0) throw new ArgumentOutOfRangeException(nameof(destinationIds), "Destination IDs must be positive.");
            }
            if (!Enum.IsDefined(typeof(RouteStopStatus), status))
                throw new ArgumentOutOfRangeException(nameof(status), "Select a supported RouteStopStatus value.");

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("Set ROUTE4ME_API_KEY before updating route-stop status.");

            var manager = new RouteStatusManagerV5(apiKey);
            var request = new SetRouteStopStatusParameters
            {
                DestinationIds = ids,
                Status = status.Description()
            };
            var response = manager.SetRouteStopStatus(request, out var error);
            return error == null && response?.Status == true;
        }
    }
}