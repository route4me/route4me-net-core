using System;
using System.Globalization;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5.AuthHistory;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    public static class AuthHistoryConfigurationExample
    {
        private const string Usage = "Usage: auth-history-config [--async] | auth-history-config --help";

        public static async Task<int> RunAsync(string[] args)
        {
            if (args == null || args.Length < 1 || args[0] != "auth-history-config")
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }
            if (args.Length == 2 && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args.Length > 2 || (args.Length == 2 && args[1] != "--async"))
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading the configuration.");
                return 2;
            }

            try
            {
                var manager = new AuthHistoryManagerV5(apiKey);
                AuthHistoryConfigurationResponse configuration;
                ResultResponse error;
                if (args.Length == 2)
                {
                    var result = await manager.GetApiConfigurationAsync().ConfigureAwait(false);
                    configuration = result.Item1;
                    error = result.Item2;
                }
                else configuration = manager.GetApiConfiguration(out error);

                if (error != null || configuration?.ApiCapabilities == null || configuration.ApiPreferences == null)
                {
                    Console.Error.WriteLine("The request did not return an available authentication-history configuration.");
                    return 1;
                }

                Console.WriteLine("Sortable fields: " + Count(configuration.ApiCapabilities.SortableFields));
                Console.WriteLine("Filterable fields: " + Count(configuration.ApiCapabilities.FilterableFields));
                Console.WriteLine("Search supported: " + Flag(configuration.ApiCapabilities.Search));
                Console.WriteLine("Server-side search required: " + Flag(configuration.ApiPreferences.ForceServerSideSearch));
                Console.WriteLine("Partial loading: " + Flag(configuration.ApiPreferences.PartialLoad));
                Console.WriteLine("Simple pagination: " + Flag(configuration.ApiPreferences.SimplePagination));
                return 0;
            }
            catch (Exception)
            {
                Console.Error.WriteLine("The authentication-history configuration request failed.");
                return 1;
            }
        }

        private static string Count(string[] fields) => fields == null ? "unspecified" : fields.Length.ToString(CultureInfo.InvariantCulture);
        private static string Flag(bool? value) => value.HasValue ? (value.Value ? "yes" : "no") : "unspecified";
    }
}