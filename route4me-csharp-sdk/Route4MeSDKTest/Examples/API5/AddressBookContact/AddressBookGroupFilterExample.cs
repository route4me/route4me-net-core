using System;
using System.IO;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Reads matching contacts using an explicit JSON file and prints only their returned count.</summary>
    public static class AddressBookGroupFilterExample
    {
        private const string Usage = "Usage: address-book-group-filter <request.json> <all|routed|unrouted> [--async]";

        /// <summary>Runs the explicit group-filter command without displaying contact data or diagnostics.</summary>
        /// <param name="args">Command, local JSON file, display filter, and optional --async flag.</param>
        /// <returns>Zero for a returned count/help, one for an unavailable response, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "address-book-group-filter" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 3 || args.Length > 4 || args[0] != "address-book-group-filter" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal) ||
                (args[2] != "all" && args[2] != "routed" && args[2] != "unrouted") ||
                (args.Length == 4 && args[3] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before filtering address-book contacts.");
                return 2;
            }

            JObject request;
            try
            {
                using (var input = File.OpenText(args[1]))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    request = JToken.ReadFrom(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) as JObject;
                    if (request == null || !(request["rules"] is JObject) || reader.Read())
                        throw new JsonSerializationException("A single JSON object with rules is required.");
                }
            }
            catch (Exception)
            {
                Console.WriteLine("The request file must contain one JSON object with a rules object.");
                return 2;
            }

            try
            {
                var manager = new AddressBookContactsManagerV5(apiKey);
                JObject response;
                ResultResponse error;
                if (args.Length == 4)
                {
                    var result = await manager.FilterAddressBookContactsByGroupRulesAsync(request, args[2]);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.FilterAddressBookContactsByGroupRules(request, out error, args[2]);
                if (error == null && response?["results"] is JArray contacts)
                {
                    Console.WriteLine("Returned address-book contacts: " + contacts.Count);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Account data may occur in diagnostics; never echo the request, response, or exception.
            }
            Console.WriteLine("Address-book contacts unavailable.");
            return 1;
        }
    }
}