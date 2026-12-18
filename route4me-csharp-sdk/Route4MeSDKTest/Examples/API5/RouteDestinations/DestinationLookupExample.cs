using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.RouteDestinations;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public static class DestinationLookupExample
    {
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args?.Length == 2 && args[0] == "destination-lookup" && args[1] == "--help")
            {
                Console.WriteLine("destination-lookup label <label-code> [--async]");
                Console.WriteLine("destination-lookup order <raw-order-uuid> [--async]");
                Console.WriteLine("Set ROUTE4ME_API_KEY. These commands read one resource and print counts or field presence only.");
                return 0;
            }

            if (args == null || (args.Length != 3 && args.Length != 4) || args[0] != "destination-lookup"
                || (args[1] != "label" && args[1] != "order") || string.IsNullOrWhiteSpace(args[2])
                || args[2].StartsWith("--", StringComparison.Ordinal)
                || (args[1] == "order" && (args[2] == "." || args[2] == ".."))
                || (args.Length == 4 && args[3] != "--async"))
            {
                Console.Error.WriteLine("Use destination-lookup --help for the required operation and existing identifier.");
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before running a lookup.");
                return 2;
            }

            try
            {
                var manager = new RouteDestinationsManagerV5(apiKey);
                bool asynchronous = args.Length == 4;
                ResultResponse error;
                if (args[1] == "label")
                {
                    SortingFilteringResource destination;
                    if (asynchronous)
                    {
                        var response = await manager.GetDestinationByLabelCodeAsync(args[2]).ConfigureAwait(false);
                        destination = response.Item1;
                        error = response.Item2;
                    }
                    else destination = manager.GetDestinationByLabelCode(args[2], out error);

                    if (error != null || destination == null) return Failed();
                    Console.WriteLine("Destination lookup response received.");
                    Console.WriteLine("Destination identifier returned: " + (destination.DestinationId.HasValue || !string.IsNullOrWhiteSpace(destination.DestinationUuid) ? "yes" : "no"));
                    Console.WriteLine("Route identifier returned: " + (!string.IsNullOrWhiteSpace(destination.RouteId) ? "yes" : "no"));
                }
                else
                {
                    // The SDK appends this value to a path; accept a raw ID and encode that one segment.
                    string orderUuid = Uri.EscapeDataString(args[2]);
                    RouteDestinationsByOrderResponse destinations;
                    if (asynchronous)
                    {
                        var response = await manager.GetDestinationsByOrderAsync(orderUuid).ConfigureAwait(false);
                        destinations = response.Item1;
                        error = response.Item2;
                    }
                    else destinations = manager.GetDestinationsByOrder(orderUuid, out error);

                    if (error != null || destinations?.Items == null || Array.Exists(destinations.Items, item => item == null)) return Failed();
                    Console.WriteLine("Destinations returned: " + destinations.Items.Length);
                    Console.WriteLine("Destination identifiers returned: " + Array.FindAll(destinations.Items, item => item.RouteDestinationId.HasValue).Length);
                }
                return 0;
            }
            catch (Exception)
            {
                return Failed();
            }
        }

        private static int Failed()
        {
            Console.Error.WriteLine("The destination lookup did not return a usable response.");
            return 1;
        }
    }
}