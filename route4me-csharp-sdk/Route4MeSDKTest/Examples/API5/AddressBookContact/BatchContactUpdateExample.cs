using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Deliberately updates explicit contacts with a request that matches the SDK wire body.</summary>
    public static class BatchContactUpdateExample
    {
        private const string Usage = "Usage: address-book-batch-update <request.json> --update [--async]";

        /// <summary>Runs only an explicitly confirmed update, printing the returned contact count.</summary>
        /// <param name="args">Command, local JSON file, --update confirmation, and optional --async flag.</param>
        /// <returns>Zero for a returned count/help, one for an unavailable result, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "address-book-batch-update" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 3 || args.Length > 4 || args[0] != "address-book-batch-update" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal) ||
                args[2] != "--update" || (args.Length == 4 && args[3] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before updating address-book contacts.");
                return 2;
            }

            AddressBookContactMultiple request;
            try
            {
                JObject supplied;
                using (var input = File.OpenText(args[1]))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    supplied = JToken.ReadFrom(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) as JObject;
                    if (supplied == null || reader.Read()) throw new JsonSerializationException();
                }
                // The existing DTO setter logs conversion failures; reject unsupported custom data first.
                var customData = supplied["address_custom_data"];
                if (customData != null && customData.Type != JTokenType.Null &&
                    (!(customData is JObject fields) || fields.Properties().Any(field => field.Value.Type != JTokenType.String && field.Value.Type != JTokenType.Null)))
                    throw new JsonSerializationException();
                request = R4MeUtils.ReadObjectNew<AddressBookContactMultiple>(supplied.ToString(Formatting.None));
                if (request?.AddressIds == null || request.AddressIds.Length == 0 || request.AddressIds.Any(id => id <= 0))
                    throw new JsonSerializationException();
                using (var input = new StringReader(R4MeUtils.SerializeObjectToJson(request)))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                    if (!JToken.DeepEquals(supplied, JToken.ReadFrom(reader))) throw new JsonSerializationException();
            }
            catch (Exception)
            {
                Console.WriteLine("The request must contain positive address_ids and exactly match the SDK JSON body; no fields may be dropped or defaulted.");
                return 2;
            }

            try
            {
                var manager = new AddressBookContactsManagerV5(apiKey);
                AddressBookContact[] contacts;
                ResultResponse error;
                if (args.Length == 4)
                {
                    var result = await manager.BatchUpdateAddressBookContactAsync(request);
                    contacts = result.Item1;
                    error = result.Item2;
                }
                else contacts = manager.BatchUpdateAddressBookContact(request, out error);
                if (error == null && contacts != null)
                {
                    Console.WriteLine("Returned updated contacts: " + contacts.Length);
                    return 0;
                }
            }
            catch (Exception)
            {
                // Response diagnostics can contain account data; do not print them.
            }
            Console.WriteLine("Updated contacts unavailable.");
            return 1;
        }
    }
}