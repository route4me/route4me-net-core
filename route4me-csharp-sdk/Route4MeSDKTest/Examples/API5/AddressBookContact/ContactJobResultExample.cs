using System;
using System.Threading.Tasks;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads an existing address-book job result without creating or polling jobs.</summary>
    public static class ContactJobResultExample
    {
        private const string Usage = "Usage: address-book-job-result <job-id> [--async]";

        /// <summary>Runs one explicit lookup and prints only the SDK's status flag.</summary>
        /// <param name="args">Command, raw job ID, and optional --async flag.</param>
        /// <returns>Zero for a displayed flag/help, one for an unavailable result, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "address-book-job-result" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 2 || args.Length > 3 || args[0] != "address-book-job-result" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1] == "--help" || args[1] == "--async" || args[1] == "." || args[1] == ".." ||
                (args.Length == 3 && args[2] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before reading an address-book job result.");
                return 2;
            }

            try
            {
                // The SDK appends this argument to its path. Escape the caller's raw ID exactly once.
                var jobId = Uri.EscapeDataString(args[1]);
                var manager = new AddressBookContactsManagerV5(apiKey);
                StatusResponse response;
                ResultResponse error;
                if (args.Length == 3)
                {
                    var result = await manager.GetContactsJobResultAsync(jobId);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.GetContactsJobResult(jobId, out error);
                if (error == null && response != null)
                {
                    Console.WriteLine("SDK job result status flag: " + (response.Status ? "true" : "false"));
                    return 0;
                }
            }
            catch (Exception)
            {
                // Do not display job IDs, credentials, raw responses, or transport diagnostics.
            }
            Console.WriteLine("Address-book job result unavailable.");
            return 1;
        }
    }
}