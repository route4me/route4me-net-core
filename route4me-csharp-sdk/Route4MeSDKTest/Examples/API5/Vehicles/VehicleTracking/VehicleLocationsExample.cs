using System;
using System.Globalization;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Reads the latest locations of explicitly supplied vehicle IDs.
    /// </summary>
    public static class VehicleLocationsExample
    {
        /// <summary>
        /// Runs the opt-in vehicle-locations command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command name, one or more vehicle IDs, and optional trailing --async.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args.Length == 2 && args[0] == "vehicle-locations" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            bool useAsync = args.Length > 1 && args[args.Length - 1] == "--async";
            int argumentCount = args.Length - (useAsync ? 1 : 0);
            if (argumentCount < 2 || args[0] != "vehicle-locations")
            {
                PrintUsage();
                return 2;
            }
            for (int index = 1; index < argumentCount; index++)
            {
                if (string.IsNullOrWhiteSpace(args[index]) || args[index] == "--help" || args[index] == "--async")
                {
                    PrintUsage();
                    return 2;
                }
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading vehicle locations.");
                return 2;
            }

            var vehicleIds = new string[argumentCount - 1];
            Array.Copy(args, 1, vehicleIds, 0, vehicleIds.Length);
            var manager = new VehicleManagerV5(apiKey);
            VehicleLocationResponse response;
            ResultResponse error;
            if (useAsync)
            {
                var result = await manager.GetVehicleLocationsAsync(vehicleIds).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.GetVehicleLocations(vehicleIds, out error);
            }

            if (response?.Data == null || error?.Status == false)
            {
                Console.Error.WriteLine("Unable to read vehicle locations.");
                return 1;
            }

            Console.WriteLine($"Received {response.Data.Length} vehicle locations.");
            foreach (var location in response.Data)
            {
                if (location == null) continue;
                string latitude = location.Latitude?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
                string longitude = location.Longitude?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
                string timestamp = location.ActivityTimestamp?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
                Console.WriteLine($"{location.VehicleId}: latitude={latitude}, longitude={longitude}, activity_timestamp={timestamp}");
            }
            return 0;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: vehicle-locations <vehicle-id> [<vehicle-id> ...] [--async]");
            Console.Error.WriteLine("Reads locations using GET /modules/api/v5.0/vehicles/location.");
        }
    }
}