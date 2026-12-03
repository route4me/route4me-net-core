using System.IO;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Locations;

namespace Route4MeSDK.Examples
{
    internal static class LocationListExample
    {
        public static int Run(string apiKey, TextWriter output, TextWriter error)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                error.WriteLine("Set ROUTE4ME_API_KEY to read locations.");
                return 2;
            }

            var manager = new LocationManagerV5(apiKey);
            var request = new LocationCombinedRequest { Page = 1, PerPage = 10 };
            var page = manager.GetLocationsList(request, out var failure);
            if (page == null || failure?.Status == false)
            {
                error.WriteLine("The location list request failed.");
                return 1;
            }

            var items = page.Items;
            output.WriteLine($"Received {items?.Length ?? 0} locations on page 1.");
            if (items != null)
            {
                foreach (var item in items)
                    output.WriteLine($"{item.AddressId} {item.AddressAlias}");
            }

            return 0;
        }
    }
}