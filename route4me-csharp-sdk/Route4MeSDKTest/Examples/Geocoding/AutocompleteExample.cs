using System;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads autocomplete once and prints only a returned results array's entry count.</summary>
    public static class AutocompleteExample
    {
        private const string Usage = "Usage: autocomplete <address> [--async]";

        /// <summary>Runs the explicit read-only example without displaying addresses or diagnostics.</summary>
        /// <param name="args">The command, an explicit address query and optional --async flag, or --help.</param>
        /// <returns>Zero for a displayed count/help, one for an unavailable summary, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "autocomplete" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 2 || args.Length > 3 || args[0] != "autocomplete" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1] == "--async" || args[1] == "--help" ||
                (args.Length == 3 && args[2] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before reading autocomplete.");
                return 2;
            }

            try
            {
                var manager = new Route4MeManager(apiKey);
                var result = args.Length == 3
                    ? await manager.AutocompleteAddressAsync(args[1])
                    : Tuple.Create(manager.AutocompleteAddress(args[1], out var error), error);
                if (string.IsNullOrEmpty(result.Item2) && result.Item1 != null &&
                    JToken.Parse(result.Item1) is JObject response &&
                    response["status"]?.Type == JTokenType.String && (string)response["status"] == "OK" &&
                    response["results"] is JArray entries)
                {
                    Console.WriteLine("Returned autocomplete entries: " + entries.Count);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Do not display addresses, credentials, response text or untrusted diagnostics.
            }
            Console.WriteLine("Autocomplete summary unavailable.");
            return 1;
        }
    }
}