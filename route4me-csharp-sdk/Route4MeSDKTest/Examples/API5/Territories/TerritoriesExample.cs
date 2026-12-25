using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

using Newtonsoft.Json;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.Territories;
using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Territories;

namespace Route4MeSDK.Examples
{
    public static class TerritoriesExample
    {
        public static async Task<int> RunAsync(string[] args)
        {
            const string usage = "territories-v5 [--lat number] [--lng number] [--date value] [--addresses true|false] [--orders true|false] [--scheduled-start value] [--scheduled-end value] [--addresses-count true|false] [--orders-count true|false] [--async]\nReads GET /modules/api/v5.0/territories. With no filters, requests all territories.\nCoordinates use a decimal point. Date values are passed unchanged to the service.\nOmitted filters remain omitted; Boolean options require explicit true or false.\nSet ROUTE4ME_API_KEY in the environment. It is sent in the bearer header.";
            if (args.Length == 2 && args[0] == "territories-v5" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }

            var query = new TerritoriesQuery();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool asynchronous = false;
            bool valid = args.Length > 0 && args[0] == "territories-v5";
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
                if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]) || args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    valid = false;
                    break;
                }
                var value = args[i];
                switch (option)
                {
                    case "--lat":
                    case "--lng":
                        valid = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var coordinate) &&
                            !double.IsNaN(coordinate) && !double.IsInfinity(coordinate) &&
                            Math.Abs(coordinate) <= (option == "--lat" ? 90 : 180);
                        if (option == "--lat") query.Latitude = coordinate;
                        else query.Longitude = coordinate;
                        break;
                    case "--date": query.Date = value; break;
                    case "--scheduled-start": query.ScheduledStart = value; break;
                    case "--scheduled-end": query.ScheduledEnd = value; break;
                    case "--addresses":
                    case "--orders":
                    case "--addresses-count":
                    case "--orders-count":
                        valid = bool.TryParse(value, out var include);
                        if (option == "--addresses") query.Addresses = include;
                        else if (option == "--orders") query.Orders = include;
                        else if (option == "--addresses-count") query.AddressesCount = include;
                        else query.OrdersCount = include;
                        break;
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
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting territories.");
                return 2;
            }

            var manager = new TerritoryManagerV5(apiKey);
            TerritoriesResponse territories;
            ResultResponse error;
            if (asynchronous)
            {
                var response = await manager.GetTerritoriesAsync(query).ConfigureAwait(false);
                territories = response.Item1;
                error = response.Item2;
            }
            else
            {
                territories = manager.GetTerritories(query, out error);
            }
            if (error != null || territories?.Results == null)
            {
                Console.Error.WriteLine("The territories request did not return a territories collection.");
                return 1;
            }

            Console.WriteLine($"Received {territories.Results.Length} territories.");
            Console.WriteLine(JsonConvert.SerializeObject(territories, Formatting.Indented));
            return 0;
        }
    }
}