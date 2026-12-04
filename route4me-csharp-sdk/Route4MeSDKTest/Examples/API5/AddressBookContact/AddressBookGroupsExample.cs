using System;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads V5 address-book groups without displaying group or filter contents.</summary>
    public static class AddressBookGroupsExample
    {
        /// <summary>Performs one lookup using ROUTE4ME_API_KEY and prints only the returned group count.</summary>
        /// <param name="asynchronous">Whether to call the SDK's asynchronous method.</param>
        /// <returns>Zero for a count, one for an unavailable result, or two for a missing environment key.</returns>
        public static async Task<int> RunAsync(bool asynchronous)
        {
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before reading address-book groups.");
                return 2;
            }

            try
            {
                var manager = new AddressBookContactsManagerV5(apiKey);
                JObject response;
                ResultResponse error;
                if (asynchronous)
                {
                    var result = await manager.GetAddressBookGroupsAsync();
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.GetAddressBookGroups(out error);

                if (error == null && response?["results"] is JArray groups)
                {
                    Console.WriteLine("Returned address-book groups: " + groups.Count);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Transport diagnostics can contain account data; keep the example output limited.
            }

            Console.WriteLine("Address-book groups unavailable.");
            return 1;
        }
    }
}