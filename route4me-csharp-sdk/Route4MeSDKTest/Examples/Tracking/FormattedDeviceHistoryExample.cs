using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.Tracking
{
    /// <summary>Writes today's device history for a route to a caller-owned stream.</summary>
    public static class FormattedDeviceHistoryExample
    {
        /// <summary>Writes the CSV bytes on success and returns the SDK error if the request fails.</summary>
        public static async Task<ResultResponse> WriteCsvAsync(string apiKey, string routeId, Stream destination,
            CancellationToken cancellationToken = default)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));

            using (var manager = new FormattedDeviceHistoryManager(apiKey))
            {
                var query = new GPSParameters { RouteId = routeId, Format = "csv", TimePeriod = "today" };
                var result = await manager.GetDeviceLocationHistoryAsync(query, cancellationToken).ConfigureAwait(false);
                if (result.Item2 != null) return result.Item2;

                var bytes = result.Item1;
                await destination.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
                return null;
            }
        }
    }
}
