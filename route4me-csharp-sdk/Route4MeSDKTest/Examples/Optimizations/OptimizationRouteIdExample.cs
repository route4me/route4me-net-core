using System;
using System.Threading.Tasks;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Reads the first route ID from an existing optimization supplied by the caller.
    /// </summary>
    public static class OptimizationRouteIdExample
    {
        /// <summary>
        /// Runs the opt-in route-id command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command name, an existing optimization ID, and optional trailing --async.</param>
        /// <returns>Zero on success, one on request failure or no route ID, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args.Length == 2 && args[0] == "route-id" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            if ((args.Length != 2 && args.Length != 3) || args[0] != "route-id" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1] == "--async" || args[1] == "--help" ||
                (args.Length == 3 && args[2] != "--async"))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading a route ID.");
                return 2;
            }

            var manager = new Route4MeManager(apiKey);
            string routeId;
            string error;
            if (args.Length == 3)
            {
                var result = await manager.GetRouteIdAsync(args[1]).ConfigureAwait(false);
                routeId = result.Item1;
                error = result.Item2;
            }
            else
            {
                routeId = manager.GetRouteId(args[1], out error);
            }

            if (!string.IsNullOrEmpty(error))
            {
                Console.Error.WriteLine("Unable to read a route ID from the optimization.");
                return 1;
            }
            if (string.IsNullOrWhiteSpace(routeId))
            {
                Console.Error.WriteLine("No route ID was returned for this optimization.");
                return 1;
            }

            Console.WriteLine(routeId);
            return 0;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: route-id <optimization-id> [--async]");
            Console.Error.WriteLine("Reads the first route ID using GET /api.v4/optimization_problem.php.");
        }
    }
}