using System;
using System.Globalization;
using System.Text.RegularExpressions;

using Route4MeSDK.DataTypes.V5;
using Route4MeSDK.QueryTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public static class VehicleTrackExample
    {
        public static int Run(string[] args)
        {
            const string usage = "vehicle-track <vehicle-id> <start> <end>\nReads GET /api/v5.0/vehicles/{vehicle-id}/track for one vehicle.\nUse an existing vehicle ID containing letters, digits, hyphens or underscores.\nDates must be yyyy-MM-dd, with start no later than end.\nSet ROUTE4ME_API_KEY in the environment before requesting data.";
            if (args.Length == 2 && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args.Length != 4 || args[0] != "vehicle-track" || !Regex.IsMatch(args[1], "^[A-Za-z0-9_-]+$") ||
                !DateTime.TryParseExact(args[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
                !DateTime.TryParseExact(args[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) || start > end)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting a vehicle track.");
                return 2;
            }

            var manager = new VehicleManagerV5(apiKey);
            var track = manager.GetVehicleTrack(new VehicleParameters
            {
                VehicleId = args[1],
                Start = args[2],
                End = args[3]
            }, out var error);
            if (error != null || track == null)
            {
                Console.Error.WriteLine("The vehicle track request failed.");
                return 1;
            }

            var points = track.Data ?? Array.Empty<VehicleTrackItem>();
            Console.WriteLine($"Received {points.Length} track points.");
            foreach (var point in points)
                Console.WriteLine($"{point.VehicleId}: {point.Latitude}, {point.Longitude} at {point.Timestamp}");
            return 0;
        }
    }
}