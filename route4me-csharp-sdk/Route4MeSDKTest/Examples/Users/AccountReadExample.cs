using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes;
using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>
    /// Reads member capabilities or the account profile without displaying account identifiers or secrets.
    /// </summary>
    public static class AccountReadExample
    {
        /// <summary>
        /// Runs one selected read using ROUTE4ME_API_KEY.
        /// </summary>
        /// <param name="args">Command, capabilities or profile, and optional trailing --async.</param>
        /// <returns>Zero for a typed response, one for request failure, or two for invalid input.</returns>
        public static int Run(string[] args)
        {
            return RunAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> RunAsync(string[] args)
        {
            if (args?.Length == 2 && args[0] == "account-read" && args[1] == "--help")
            {
                PrintUsage();
                return 0;
            }
            if (args == null || args.Length < 2 || args.Length > 3 || args[0] != "account-read" ||
                (args[1] != "capabilities" && args[1] != "profile") ||
                (args.Length == 3 && args[2] != "--async"))
            {
                PrintUsage();
                return 2;
            }

            string apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before reading account information.");
                return 2;
            }

            try
            {
                if (args[1] == "capabilities")
                {
                    var manager = new Route4MeManager(apiKey);
                    MemberCapabilities response;
                    string error;
                    if (args.Length == 3)
                    {
                        var result = await manager.GetMemberCapabilitiesAsync(apiKey).ConfigureAwait(false);
                        response = result.Item1;
                        error = result.Item2;
                    }
                    else
                    {
                        response = manager.GetMemberCapabilities(apiKey, out error);
                    }
                    if (!string.IsNullOrEmpty(error) || response == null) return RequestFailed();

                    Console.WriteLine("Member capabilities retrieved.");
                    Console.WriteLine($"Feature flags returned: {Count(response.Features?.Count)}");
                    Console.WriteLine($"Enabled feature flags: {Count(response.Features?.Values.Count(enabled => enabled))}");
                    Console.WriteLine($"Travel modes returned: {Count(response.TravelModes?.Count)}");
                    Console.WriteLine($"Licensed modules returned: {Count(response.LicensedModules?.Length)}");
                    return 0;
                }

                var profileManager = new AccountProfileManagerV5(apiKey);
                AccountProfile profile;
                ResultResponse profileError;
                if (args.Length == 3)
                {
                    var result = await profileManager.GetAccountProfileAsync().ConfigureAwait(false);
                    profile = result.Item1;
                    profileError = result.Item2;
                }
                else
                {
                    profile = profileManager.GetAccountProfile(out profileError);
                }
                if (profileError != null || profile == null) return RequestFailed();

                Console.WriteLine("Account profile retrieved.");
                Console.WriteLine($"Member identifier returned: {Presence(profile.MemberIId.HasValue)}");
                Console.WriteLine($"Root member identifier returned: {Presence(profile.RootMemberId.HasValue)}");
                Console.WriteLine($"Preferred units returned: {Presence(!string.IsNullOrWhiteSpace(profile.PreferredUnits))}");
                return 0;
            }
            catch (Exception)
            {
                return RequestFailed();
            }
        }

        private static string Count(int? count) => count?.ToString(CultureInfo.InvariantCulture) ?? "not returned";

        private static string Presence(bool present) => present ? "yes" : "no";

        private static int RequestFailed()
        {
            Console.Error.WriteLine("Unable to read the requested account information.");
            return 1;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage: account-read <capabilities|profile> [--async]");
            Console.Error.WriteLine("Reads one resource for the supplied API key and prints only counts or field-presence indicators.");
        }
    }
}