using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Newtonsoft.Json.Linq;

using Route4MeSDK.DataTypes.V5;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Orders;

namespace Route4MeSDK.Examples
{
    public static class OrderGroupsExample
    {
        private const string Usage = "order-groups <start YYYY-MM-DD> <end YYYY-MM-DD> <numeric-status> [numeric-status ...] [--async]";

        public static async Task<int> RunAsync(string[] args)
        {
            if (args?.Length == 2 && args[0] == "order-groups" && args[1] == "--help")
            {
                Console.WriteLine(Usage);
                return 0;
            }
            var asynchronous = args?.LastOrDefault() == "--async";
            var count = (args?.Length ?? 0) - (asynchronous ? 1 : 0);
            if (count < 4 || args[0] != "order-groups"
                || !DateTime.TryParseExact(args[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                || !DateTime.TryParseExact(args[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
                || end < start)
                return InvalidInput();
            var statuses = new long[count - 3];
            for (int index = 3; index < count; index++)
                if (!long.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out statuses[index - 3]))
                    return InvalidInput();

            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before requesting order groups.");
                return 2;
            }
            try
            {
                var manager = new OrderManagerV5(key);
                var filters = new OrderGroupFilters
                {
                    ScheduledForRange = new[] { args[1], args[2] },
                    Statuses = statuses
                };
                JObject response;
                ResultResponse error;
                if (asynchronous)
                {
                    var result = await manager.GetOrderGroupsAsync(filters).ConfigureAwait(false);
                    response = result.Item1;
                    error = result.Item2;
                }
                else response = manager.GetOrderGroups(filters, out error);
                var data = response?["data"] as JObject;
                var items = data?["items"] as JArray;
                if (error != null || items == null || items.Any(item => item.Type != JTokenType.Object))
                    return Unavailable();
                Console.WriteLine("Returned grouping entries: " + items.Count.ToString(CultureInfo.InvariantCulture));
                return 0;
            }
            catch (Exception)
            {
                return Unavailable();
            }
        }

        private static int InvalidInput()
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        private static int Unavailable()
        {
            Console.Error.WriteLine("The order grouping result is unavailable.");
            return 1;
        }
    }
}