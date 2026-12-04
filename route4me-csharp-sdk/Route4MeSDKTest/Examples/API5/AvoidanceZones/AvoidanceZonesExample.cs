using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.AvoidanceZones;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.AvoidanceZones;

namespace Route4MeSDK.Examples
{
    public static class AvoidanceZonesExample
    {
        public static async Task<int> RunAsync(string[] args)
        {
            const string usage = "avoidance-zones-v5 [--position-lat number] [--position-lng number] [--distance number] [--async]\nReads GET /modules/api/v5.0/avoidance and prints only the returned zone count.\nAll filters are optional. Use finite numbers with a decimal point; explicit zero is retained.\nOmitted distance uses the service default. Set ROUTE4ME_API_KEY in the environment for bearer authentication.";
            if (args.Length == 2 && args[0] == "avoidance-zones-v5" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }

            var query = new AvoidanceZonesQuery();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool asynchronous = false;
            bool valid = args.Length > 0 && args[0] == "avoidance-zones-v5";
            for (int i = 1; valid && i < args.Length; i++)
            {
                var option = args[i];
                if (!seen.Add(option))
                {
                    valid = false;
                    break;
                }
                if (option == "--async")
                {
                    asynchronous = true;
                    continue;
                }
                if (++i >= args.Length || !double.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    double.IsNaN(value) || double.IsInfinity(value))
                {
                    valid = false;
                    break;
                }
                switch (option)
                {
                    case "--position-lat": query.PositionLatitude = value; break;
                    case "--position-lng": query.PositionLongitude = value; break;
                    case "--distance": query.Distance = value; break;
                    default: valid = false; break;
                }
            }
            if (!valid)
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting avoidance zones.");
                return 2;
            }

            var manager = new AvoidanceZoneManagerV5(apiKey);
            AvoidanceZonesResponse zones;
            ResultResponse error;
            if (asynchronous)
            {
                var response = await manager.GetAvoidanceZonesAsync(query).ConfigureAwait(false);
                zones = response.Item1;
                error = response.Item2;
            }
            else zones = manager.GetAvoidanceZones(query, out error);

            if (error != null || zones?.Results == null || zones.Results.Any(zone => zone == null))
            {
                Console.Error.WriteLine("The request did not return an available avoidance-zone collection.");
                return 1;
            }
            Console.WriteLine($"Received {zones.Results.Length} avoidance zones.");
            return 0;
        }
    }
}