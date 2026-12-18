using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.DataTypes.V5;
using Route4MeSDKLibrary.DataTypes.V5.Orders;
using Route4MeSDKLibrary.Managers;

namespace Route4MeSDK.Examples
{
    /// <summary>Explicitly submits caller-supplied new orders without treating acknowledgment as completion.</summary>
    public static class BatchOrderCreateExample
    {
        private const string Usage = "Usage: orders-batch-create <request.json> --create [--async]";

        /// <summary>Runs the selected existing batch-create method using ROUTE4ME_API_KEY.</summary>
        /// <param name="args">Command, JSON file, --create confirmation, and optional --async flag.</param>
        /// <returns>Zero for acknowledgment/help, one for unavailable acknowledgment, two for invalid input.</returns>
        public static async Task<int> RunAsync(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "orders-batch-create" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args == null || args.Length < 3 || args.Length > 4 || args[0] != "orders-batch-create" ||
                string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal) ||
                args[2] != "--create" || (args.Length == 4 && args[3] != "--async"))
            {
                Console.WriteLine(Usage);
                return 2;
            }
            var apiKey = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Set ROUTE4ME_API_KEY before creating orders.");
                return 2;
            }

            BatchCreateOrdersRequest request;
            try
            {
                JObject supplied;
                using (var input = File.OpenText(args[1]))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                {
                    supplied = JToken.ReadFrom(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error }) as JObject;
                    if (supplied == null || reader.Read()) throw new JsonSerializationException();
                }
                if (supplied.Property("organization_api_key", StringComparison.OrdinalIgnoreCase) != null)
                    throw new JsonSerializationException();
                request = R4MeUtils.ReadObjectNew<BatchCreateOrdersRequest>(supplied.ToString(Formatting.None));
                if (request?.Data == null || request.Data.Length == 0 || request.Data.Any(order => order == null ||
                    order.OrderId != null || order.OrderUuid != null || string.IsNullOrWhiteSpace(order.Address1) ||
                    string.IsNullOrWhiteSpace(order.AddressAlias)))
                    throw new JsonSerializationException();
                using (var input = new StringReader(R4MeUtils.SerializeObjectToJson(request)))
                using (var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None })
                    if (!JToken.DeepEquals(supplied, JToken.ReadFrom(reader))) throw new JsonSerializationException();
            }
            catch (Exception)
            {
                Console.WriteLine("Supply new orders with address_1 and address_alias, no credentials or assigned IDs, and exactly the SDK JSON body; fields must not be dropped, added or coerced.");
                return 2;
            }

            try
            {
                var manager = new OrderManagerV5(apiKey);
                AsyncStatusResponse response;
                ResultResponse error;
                if (args.Length == 4)
                {
                    var result = await manager.BatchCreateOrdersAsync(request);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.BatchCreateOrders(request, out error);
                if (error == null && response?.Status == true)
                {
                    Console.WriteLine("Acknowledged order request count: " + request.Data.Length +
                        ". Async processing: " + (response.Async ? "true" : "false") + ". Completion is not verified.");
                    return 0;
                }
            }
            catch (Exception)
            {
                // Account data can appear in transport diagnostics; print only the outcome.
            }
            Console.WriteLine("Batch order creation acknowledgment unavailable; completion is not verified.");
            return 1;
        }
    }
}