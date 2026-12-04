using System;
using System.Globalization;
using System.Threading.Tasks;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Explicitly deletes one caller-selected destination and prints no destination data.</summary>
    public static class RouteDestinationDeletionExample
    {
        /// <summary>Runs the example with a positive destination ID followed by --delete.</summary>
        /// <param name="args">The destination ID and the exact --delete opt-in.</param>
        /// <returns>Zero when an object response is received; otherwise one.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args == null || args.Length != 2 || args[1] != "--delete" ||
                !long.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            {
                Console.Error.WriteLine("Supply a positive destination ID followed by --delete.");
                return 1;
            }

            var credential = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(credential))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY.");
                return 1;
            }

            var result = await new RouteDestinationsManagerV5(credential).DeleteDestinationAsync(id).ConfigureAwait(false);
            if (result.Item2 != null || result.Item1 == null)
            {
                Console.Error.WriteLine("No successful destination deletion response was received.");
                return 1;
            }

            Console.WriteLine("Destination deletion response received.");
            return 0;
        }
    }
}