using System;
using System.Globalization;
using System.Linq;

using Route4MeSDKLibrary.Managers;
using Route4MeSDKLibrary.QueryTypes.V5.Schedules;

namespace Route4MeSDK.Examples
{
    /// <summary>Looks up existing scheduled-route copies without creating or changing routes.</summary>
    public static class ScheduleCopiesExample
    {
        public static int Run(string[] args)
        {
            const string usage = "schedule-copies <raw-route-id> <raw-schedule-uid> <route-date YYYY-MM-DD>\nSet ROUTE4ME_API_KEY in the environment. Reads existing copies using one POST request; creates or changes nothing.";
            if (args != null && args.Length == 2 && args[0] == "schedule-copies" && args[1] == "--help")
            {
                Console.WriteLine(usage);
                return 0;
            }

            if (args == null || args.Length != 4 || args[0] != "schedule-copies" ||
                !IsIdentifier(args[1]) || !IsIdentifier(args[2]) ||
                !DateTime.TryParseExact(args[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                Console.Error.WriteLine(usage);
                return 2;
            }

            var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                Console.Error.WriteLine("Set ROUTE4ME_API_KEY before looking up scheduled-route copies.");
                return 2;
            }

            try
            {
                var request = new GetRouteScheduleCopiesRequest
                {
                    RouteId = args[1],
                    ScheduleId = args[2],
                    RouteDate = args[3]
                };
                var response = new SchedulesManagerV5(key).GetRouteScheduleCopies(request, out var error);
                if (error != null || response?.ScheduledRoutes == null || response.ScheduledRoutes.Any(item => item == null))
                    return Failed();

                Console.WriteLine($"Scheduled copies returned: {response.ScheduledRoutes.Length}");
                Console.WriteLine($"Copies with route identifiers: {response.ScheduledRoutes.Count(item => !string.IsNullOrWhiteSpace(item.ChildRouteId))}");
                return 0;
            }
            catch (Exception)
            {
                return Failed();
            }
        }

        private static bool IsIdentifier(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && !value.StartsWith("--", StringComparison.Ordinal);
        }

        private static int Failed()
        {
            Console.Error.WriteLine("Scheduled-route copies could not be read.");
            return 1;
        }
    }
}