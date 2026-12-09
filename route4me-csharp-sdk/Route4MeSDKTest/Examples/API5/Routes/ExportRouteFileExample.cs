using System;
using System.IO;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDKTest.Examples.Routes
{
    /// <summary>Exports one route as CSV to a stream supplied by the caller.</summary>
    public static class ExportRouteFileExample
    {
        /// <summary>Writes the exported bytes and returns the SDK error if the request fails.</summary>
        public static async Task<ResultResponse> WriteAsync(string apiKey, string routeId, Stream destination)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));

            using (var manager = new RouteExportManagerV5(apiKey))
            {
                var result = await manager.ExportRouteAsync(routeId).ConfigureAwait(false);
                if (result.Item2 != null) return result.Item2;

                var bytes = result.Item1;
                await destination.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                return null;
            }
        }
    }
}
