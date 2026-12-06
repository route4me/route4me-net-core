using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes;

namespace Route4MeSDK.Examples
{
    /// <summary>Renames only the explicitly supplied route and prints no route records or diagnostics.</summary>
    public static class RenameRouteExample
    {
        private const string Usage = "Usage: rename-route <route-id> <new-name> --rename [--async]";

        /// <summary>Runs one deliberately requested rename and displays only the returned flags.</summary>
        /// <param name="args">The command, raw route ID, exact new name, required --rename, and optional --async.</param>
        /// <returns>Zero only for consistent affirmative flags/help; one for an unconfirmed result; two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "rename-route" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 4 || args.Length > 5 || args[0] != "rename-route" ||
                string.IsNullOrEmpty(args[1]) || args[1] == "--rename" || args[1] == "--async" || args[1] == "--help" ||
                string.IsNullOrEmpty(args[2]) || args[3] != "--rename" || (args.Length == 5 && args[4] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before renaming a route.");
                return 2;
            }
            try
            {
                var manager = new Route4MeManager(key);
                Tuple<RouteRenameResponse, string> result;
                if (args.Length == 5) result = await manager.RenameRouteAsync(args[1], args[2]);
                else result = Tuple.Create(manager.RenameRoute(args[1], args[2], out var error), error);
                if (string.IsNullOrEmpty(result.Item2) && result.Item1 != null)
                {
                    var response = result.Item1;
                    Console.WriteLine("API rename flags: success=" + Flag(response.Success) + ", status=" + Flag(response.Status) + ".");
                    return (response.Success == true || response.Status == true) && response.Success != false && response.Status != false &&
                        string.IsNullOrEmpty(response.Error) ? 0 : 1;
                }
            }
            catch (Exception)
            {
                // Never print names, IDs, credentials, request URIs, response records or error text.
            }
            Console.WriteLine("Rename response unavailable.");
            return 1;
        }

        private static string Flag(bool? value) => value.HasValue ? (value.Value ? "true" : "false") : "not returned";
    }
}