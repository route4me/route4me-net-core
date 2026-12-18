using System;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads drivers once and prints only a returned array's entry count.</summary>
    public static class DriversReadExample
    {
        private const string Usage = "Usage: drivers [--async]";

        /// <summary>Runs the explicit read-only example without printing response or error text.</summary>
        /// <param name="args">The drivers command and optional --async or --help flag.</param>
        /// <returns>Zero for a displayed count/help, one for an unavailable summary, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "drivers" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 1 || args.Length > 2 || args[0] != "drivers" ||
                (args.Length == 2 && args[1] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before reading drivers.");
                return 2;
            }

            try
            {
                var manager = new Route4MeManager(apiKey);
                Tuple<string, string> result;
                if (args.Length == 2) result = await manager.GetDriversAsync();
                else result = Tuple.Create(manager.GetDrivers(out var error), error);
                if (string.IsNullOrEmpty(result.Item2) && result.Item1 != null && JToken.Parse(result.Item1) is JArray entries)
                {
                    Console.WriteLine("Returned driver entries: " + entries.Count);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Never print credentials, request URLs, response data or untrusted diagnostics.
            }
            Console.WriteLine("Driver summary unavailable.");
            return 1;
        }
    }
}