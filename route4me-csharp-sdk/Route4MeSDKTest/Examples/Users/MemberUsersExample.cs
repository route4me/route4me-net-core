using System;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads one page of member users and prints the number returned.</summary>
    public static class MemberUsersExample
    {
        /// <summary>Runs the member-users command using the API key from the environment.</summary>
        /// <param name="args">The command, a limit and an offset, or the help flag.</param>
        /// <returns>Zero on success, one on a request failure, or two on invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            const string usage = "Usage: member-users <limit> <offset>";
            if (args.Length == 2 && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }
            if (args.Length != 3 || !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var limit)
                || !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var offset))
            {
                Console.WriteLine(usage);
                return 2;
            }

            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before listing member users.");
                return 2;
            }

            var result = await new Route4MeManager(key).GetMemberUsersAsync(limit, offset);
            if (string.IsNullOrEmpty(result.Item2) && result.Item1 != null)
            {
                try
                {
                    using (var page = JsonDocument.Parse(result.Item1))
                    {
                        if (page.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            Console.WriteLine("Member users returned: " + page.RootElement.GetArrayLength());
                            return 0;
                        }
                    }
                }
                catch (JsonException)
                {
                    // Responses can contain private account data. Report only whether a count was available.
                }
            }

            Console.WriteLine("Member user list unavailable.");
            return 1;
        }
    }
}
