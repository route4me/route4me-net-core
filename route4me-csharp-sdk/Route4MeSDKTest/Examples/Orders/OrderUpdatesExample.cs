using System;
using System.Globalization;
using System.Threading.Tasks;

using Route4MeSDKLibrary.DataTypes;
using Route4MeSDKLibrary.QueryTypes;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Reads order updates from an explicitly supplied Unix timestamp.
    /// </summary>
    public static class OrderUpdatesExample
    {
        /// <summary>
        /// Runs the opt-in order-updates command using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command name, Unix seconds, and optional trailing --async.</param>
        /// <returns>Zero on success, one on request failure, or two for invalid input or missing credentials.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args?.Length == 2 && args[0] == "order-updates" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }

            if (args == null || args.Length < 2 || args.Length > 3 || args[0] != "order-updates" ||
                (args.Length == 3 && args[2] != "--async") ||
                !long.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp) || timestamp < 0)
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading order updates.");
                return 2;
            }

            var manager = new Route4MeManager(apiKey);
            var parameters = new OrderUpdatesParameters { LastKnownTs = timestamp };
            OrdersUpdatesResponse response;
            string error;
            if (args.Length == 3)
            {
                var result = await manager.GetOrdersUpdatesAsync(parameters).ConfigureAwait(false);
                response = result.Item1;
                error = result.Item2;
            }
            else
            {
                response = manager.GetOrdersUpdates(parameters, out error);
            }

            if (!string.IsNullOrEmpty(error) || response?.Data == null)
            {
                Console.Error.WriteLine("Unable to read order updates.");
                return 1;
            }

            Console.WriteLine($"Received {response.Data.Length} order updates.");
            foreach (var order in response.Data)
            {
                if (order == null) continue;
                string orderId = order.OrderId?.ToString(CultureInfo.InvariantCulture) ?? "(unknown)";
                Console.WriteLine($"Order {orderId}: updated {order.UpdatedTimestamp ?? "(unknown)"}");
            }
            return 0;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: order-updates <last-known-ts> [--async]");
            Console.Error.WriteLine("Reads /api.v4/orders/changes.php using a nonnegative Unix timestamp in seconds.");
        }
    }
}