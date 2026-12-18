using System;
using System.Linq;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.AddressBookContact;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads address clusters through the existing POST overload without displaying contact data.</summary>
    public static class AddressBookClusteringExample
    {
        /// <summary>Performs one lookup with explicit precision and prints only the returned cluster-entry count.</summary>
        /// <param name="precision">An integer precision from 1 through 12; no default is supplied.</param>
        /// <param name="asynchronous">Whether to call the SDK's asynchronous overload.</param>
        /// <returns>Zero for a count, one for an unavailable result, or two for invalid input or a missing environment key.</returns>
        public static async Task<int> RunAsync(int precision, bool asynchronous)
        {
            if (precision < 1 || precision > 12)
            {
                Console.WriteLine("Supply an integer precision from 1 through 12.");
                return 2;
            }

            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before reading address clusters.");
                return 2;
            }

            try
            {
                var parameters = new AddressBookParametersClusteringBodyRequest
                {
                    Clustering = new Clustering { Precision = precision }
                };
                var manager = new AddressBookContactsManagerV5(apiKey);
                AddressBookContactsClusteringResponse response;
                ResultResponse error;
                if (asynchronous)
                {
                    var result = await manager.GetAddressBookContactsClusteringAsync(parameters);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.GetAddressBookContactsClustering(parameters, out error);

                if (error == null && response?.Clusters != null && response.Clusters.All(item => item != null))
                {
                    Console.WriteLine("Returned cluster entries: " + response.Clusters.Length);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Do not print transport diagnostics, which can contain account or contact data.
            }

            Console.WriteLine("Address cluster result unavailable.");
            return 1;
        }
    }
}